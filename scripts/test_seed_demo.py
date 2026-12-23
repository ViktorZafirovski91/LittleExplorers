#!/usr/bin/env python3
"""Tests for scripts/seed_demo.py. Usage: python3 -I -m unittest scripts/test_seed_demo.py  (stdlib only, no real API)."""
import copy
import io
import json
import os
import sys
import tempfile
import threading
import unittest
import uuid
from http.server import BaseHTTPRequestHandler, HTTPServer

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import seed_demo as sd  # noqa: E402


class LocalhostGuard(unittest.TestCase):
    def test_allowed(self):
        for url, host in [("http://localhost:5000", "localhost"), ("http://127.0.0.1:5000", "127.0.0.1"),
                          ("http://[::1]:5000", "::1"), ("https://localhost", "localhost"), ("HTTP://LOCALHOST:1", "localhost")]:
            self.assertEqual(sd.check_local_url(url)[1], host, url)

    def test_refused(self):
        bad = ["http://example.com", "http://localhost.evil.com", "http://evil.com.localhost.evil.com", "http://localhost@evil.com",
               "http://evil.com@localhost", "http://user:pw@localhost:5000", "http://evil.com\\@localhost", "http://127.0.0.1.evil.com",
               "http://localhost.:5000", "http://0.0.0.0:5000", "http://127.0.0.2", "http://[::2]", "http://localhost%2eevil.com",
               "ftp://localhost", "localhost:5000", "//localhost", "", "http://", "http://localhost:99999", "http://local host",
               "http://localhost\n.evil.com", "http://10.0.0.5:5000", "http://192.168.1.2"]
        for url in bad:
            with self.assertRaises(sd.SeedError, msg=url):
                sd.check_local_url(url)

    def test_base_url_is_rebuilt(self):
        self.assertEqual(sd.base_url("http://localhost:5000"), "http://localhost:5000/api/v1")
        self.assertEqual(sd.base_url("http://[::1]:5000"), "http://[::1]:5000/api/v1")

    def test_main_refuses_before_any_request(self):
        with tempfile.TemporaryDirectory() as d:
            Stub.reset()
            srv = start_stub()
            try:
                port = srv.server_address[1]
                # Stub listens on 127.0.0.1; a lookalike host must be refused without contacting it.
                rc = sd.main(["--api-url", f"http://localhost.evil.com:{port}"], env={}, out=lambda *_: None)
                self.assertEqual(rc, 1)
                self.assertEqual(Stub.requests, [])
            finally:
                srv.shutdown()
                srv.server_close()


class ContentValidation(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        with open(sd.DEFAULT_CONTENT, encoding="utf-8") as f:
            cls.data = json.load(f)

    def mutated(self, fn):
        d = copy.deepcopy(self.data)
        fn(d)
        return d

    def test_shipped_file_is_valid_and_meets_the_brief(self):
        d = sd.validate_content(copy.deepcopy(self.data))
        self.assertEqual(len(d["categories"]), 5)
        self.assertGreaterEqual(len(d["questions"]), 20)
        self.assertEqual({b for q in d["questions"] for b in q["ageBands"]}, set(sd.AGE_BANDS))
        self.assertIn("no native", d["notice"].lower())
        self.assertTrue({q["isFree"] for q in d["questions"]} == {True, False})
        for c in d["categories"]:
            self.assertGreaterEqual(sum(q["category"] == c["slug"] for q in d["questions"]), 3)

    def test_every_question_has_stacked_layers_and_layered_quiz(self):
        for q in self.data["questions"]:
            for lang in sd.LANGS:
                t = q[lang]
                layers = [i["layer"] for i in t["quiz"]]
                self.assertIn(1, layers, q["mk"]["title"])
                self.assertTrue(all(l in (1, 2, 3) for l in layers))
            self.assertEqual([i["layer"] for i in q["mk"]["quiz"]], [i["layer"] for i in q["en"]["quiz"]])
        self.assertTrue({2, 3} <= {i["layer"] for q in self.data["questions"] for i in q["mk"]["quiz"]})

    def test_rejections(self):
        cases = {
            "no notice": lambda d: d.pop("notice"),
            "unknown category": lambda d: d["questions"][0].update(category="nope"),
            "bad age band": lambda d: d["questions"][0].update(ageBands=["3-4"]),
            "empty age bands": lambda d: d["questions"][0].update(ageBands=[]),
            "duplicate title": lambda d: d["questions"][1]["mk"].update(title=d["questions"][0]["mk"]["title"]),
            "missing en": lambda d: d["questions"][0].pop("en"),
            "empty level": lambda d: d["questions"][0]["en"].update(level8To10=" "),
            "level too long": lambda d: d["questions"][0]["mk"].update(level5To7="x" * 2001),
            "no objective": lambda d: d["questions"][0]["mk"].update(learningObjective=""),
            "no source": lambda d: d["questions"][0].update(source={"citation": ""}),
            "bad url": lambda d: d["questions"][0]["source"].update(url="javascript:alert(1)"),
            "quiz too short": lambda d: d["questions"][0]["mk"].update(quiz=d["questions"][0]["mk"]["quiz"][:1]),
            "bad correctIndex": lambda d: d["questions"][0]["mk"]["quiz"][0].update(correctIndex=9),
            "true_false 3 options": lambda d: d["questions"][0]["mk"]["quiz"][1].update(options=["a", "b", "c"]),
            "bad kind": lambda d: d["questions"][0]["mk"]["quiz"][0].update(kind="essay"),
            "quiz parity": lambda d: d["questions"][0]["en"]["quiz"][0].update(correctIndex=1),
            "all free": lambda d: [q.update(isFree=True) for q in d["questions"]],
            "bad slug": lambda d: d["categories"][0].update(slug="Bad Slug"),
            "tag with comma": lambda d: d["questions"][0].update(tags=["a,b"]),
            "layer 2 repeats layer 1": lambda d: d["questions"][0]["en"].update(level8To10=d["questions"][0]["en"]["level5To7"]),
            "layer 3 repeats a sentence of layer 2": lambda d: d["questions"][0]["mk"].update(
                level11To12=d["questions"][0]["mk"]["level11To12"] + " " + d["questions"][0]["mk"]["level8To10"].split(".")[0] + "."),
            "layer 3 repeats layer 1": lambda d: d["questions"][5]["mk"].update(level11To12=d["questions"][5]["mk"]["level5To7"]),
            "quiz layer 0": lambda d: d["questions"][0]["mk"]["quiz"][0].update(layer=0),
            "quiz layer 4": lambda d: d["questions"][0]["en"]["quiz"][0].update(layer=4),
            "quiz layer missing": lambda d: d["questions"][0]["mk"]["quiz"][0].pop("layer"),
            "quiz layer not a number": lambda d: d["questions"][0]["mk"]["quiz"][0].update(layer="1"),
            "quiz layer is bool": lambda d: d["questions"][0]["mk"]["quiz"][0].update(layer=True),
            "no layer-1 quiz item": lambda d: [i.update(layer=2) for l in ("mk", "en") for i in d["questions"][0][l]["quiz"]],
            "quiz layer differs MK/EN": lambda d: d["questions"][0]["en"]["quiz"][0].update(layer=2),
        }
        for name, fn in cases.items():
            with self.assertRaises(sd.SeedError, msg=name):
                sd.validate_content(self.mutated(fn))


# ---------------------------------------------------------------- stub API server (in memory, mimics the real contract)

class Stub:
    requests = []
    state = {}

    @classmethod
    def reset(cls, outbox=None):
        cls.requests = []
        cls.outbox = outbox
        cls.state = {"cats": {}, "qs": {}, "users": {}, "releases": {}, "profiles": [], "pin": False, "plan": "free", "last_release": {}}


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def reply(self, status, body=None):
        raw = json.dumps(body).encode() if body is not None else b""
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(raw)))
        self.end_headers()
        self.wfile.write(raw)

    def handle_any(self):
        n = int(self.headers.get("Content-Length") or 0)
        body = json.loads(self.rfile.read(n)) if n else None
        path = self.path[len("/api/v1"):]
        who = (self.headers.get("Authorization") or "").replace("Bearer ", "")
        S = Stub.state
        Stub.requests.append((self.command, path.split("?")[0], who))
        p = path.split("?")[0].strip("/").split("/")
        m = self.command
        if p == ["auth", "login"]:
            u = S["users"].get(body["email"])
            if body["email"] == "admin@example.test" and body["password"] == "adminpw":
                return self.reply(200, {"accessToken": "admin"})
            if u and u["pw"] == body["password"] and u["confirmed"]:
                return self.reply(200, {"accessToken": u["role"]})
            return self.reply(401, {"title": "Sign-in failed."})
        if p == ["admin", "staff"]:
            if body["email"] in S["users"]:
                return self.reply(409, {"title": "exists"})
            S["users"][body["email"]] = {"pw": body["password"], "confirmed": True, "role": "reviewer"}
            return self.reply(201, {})
        if p == ["cms", "categories"]:
            if m == "GET":
                return self.reply(200, [{"id": k, "slug": v["slug"], "names": v["names"]} for k, v in S["cats"].items()])
            cid = str(uuid.uuid4())
            S["cats"][cid] = {"slug": body["slug"], "names": {}}
            return self.reply(201, {"id": cid})
        if p[:2] == ["cms", "categories"] and p[3] == "translations":
            S["cats"][p[2]]["names"][p[4]] = body["name"]
            return self.reply(204)
        if p == ["cms", "questions"]:
            if m == "GET":
                return self.reply(200, [{"id": k, "translations": [{"locale": l, "title": t["title"], "status": t["status"]} for l, t in v["tr"].items()]}
                                        for k, v in S["qs"].items()])
            qid = str(uuid.uuid4())
            S["qs"][qid] = {"tr": {}, "sources": []}
            return self.reply(201, {"id": qid})
        if p[:2] == ["cms", "questions"] and len(p) == 3:
            q = S["qs"][p[2]]
            return self.reply(200, {"sources": q["sources"], "translations": [{"locale": l, "status": t["status"]} for l, t in q["tr"].items()]})
        if p[:2] == ["cms", "questions"] and p[3] == "sources":
            S["qs"][p[2]]["sources"].append(body)
            for t in S["qs"][p[2]]["tr"].values():
                t["status"] = "machine_draft"
            return self.reply(201, {"id": "s"})
        if p[:2] == ["cms", "questions"] and p[3] == "translations":
            q, loc, act = S["qs"][p[2]], p[4], p[5] if len(p) > 5 else None
            if act is None:
                q["tr"][loc] = {"title": body["title"], "status": "machine_draft", "quiz": body["quiz"]}
                return self.reply(200, {})
            t = q["tr"][loc]
            if act == "check" and t["status"] == "machine_draft" and q["sources"] and who == "reviewer":
                t["status"] = "founder_checked"
                return self.reply(200, {})
            if act == "approve" and t["status"] == "founder_checked" and who == "reviewer":
                t["status"] = "approved"
                return self.reply(200, {})
            return self.reply(409, {"title": "bad transition"})
        if p[:2] == ["cms", "releases"]:
            lang = p[2]
            snapshot = sorted((k, t["title"]) for k, v in S["qs"].items() for l, t in v["tr"].items() if l == lang and t["status"] == "approved")
            if S["last_release"].get(lang) == snapshot:  # the real API: 409 "Nothing has changed ..."
                return self.reply(409, {"detail": "Nothing has changed since version 1; there is nothing new to publish."})
            S["last_release"][lang] = snapshot
            S["releases"][lang] = S["releases"].get(lang, 0) + 1
            return self.reply(200, {"version": S["releases"][lang]})
        if p[:2] == ["content", "releases"] and p[3] == "latest":
            if len(p) == 5:
                return self.reply(200 if S["plan"] != "free" else 403, {})
            return self.reply(200, {"questions": [{"id": k} for k in S["qs"]]})
        if p == ["auth", "register"]:
            S["users"][body["email"]] = {"pw": body["password"], "confirmed": False, "role": "family", "id": str(uuid.uuid4())}
            with open(os.path.join(Stub.outbox, f"{len(os.listdir(Stub.outbox)):05d}.txt"), "w", encoding="utf-8") as f:
                f.write(f"To: {body['email']}\nSubject: Confirm\n\nuserId: {S['users'][body['email']]['id']}\ncode: abc123\n")
            return self.reply(202)
        if p == ["auth", "confirm-email"]:
            for u in S["users"].values():
                if u.get("id") == body["userId"] and body["code"] == "abc123":
                    u["confirmed"] = True
                    return self.reply(204)
            return self.reply(400)
        if p == ["family", "pin"]:
            if S["pin"]:
                return self.reply(403, {})
            S["pin"] = True
            return self.reply(204)
        if p == ["billing", "entitlement"]:
            return self.reply(200, {"plan": S["plan"]})
        if p[:3] == ["billing", "admin", "families"]:
            assert body["plan"] == "Family" and body["source"] == "manual" and body["reason"] and body["expiresAt"].endswith("Z")
            S["plan"] = "family"
            return self.reply(201, {})
        if p == ["profiles"]:
            if m == "GET":
                return self.reply(200, S["profiles"])
            if len(S["profiles"]) >= (4 if S["plan"] == "family" else 1):
                return self.reply(409, {"title": "Your plan allows up to 1 child profile(s)."})
            S["profiles"].append({"displayName": body["displayName"]})
            return self.reply(201, body)
        return self.reply(404, {"title": "unknown " + path})

    do_GET = do_POST = do_PUT = handle_any


def start_stub():
    srv = HTTPServer(("127.0.0.1", 0), Handler)
    threading.Thread(target=srv.serve_forever, daemon=True).start()
    return srv


class IdempotentFlow(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        Stub.reset(self.tmp.name)
        self.srv = start_stub()
        self.url = f"http://127.0.0.1:{self.srv.server_address[1]}"
        self.env = {"Identity__BootstrapAdmin__Email": "admin@example.test", "Identity__BootstrapAdmin__Password": "adminpw",
                    "DEMO_OUTBOX_PATH": self.tmp.name}

    def tearDown(self):
        self.srv.shutdown()
        self.srv.server_close()
        self.tmp.cleanup()

    def run_main(self, *extra):
        lines = []
        rc = sd.main(["--api-url", self.url, *extra], env=self.env, out=lines.append)
        return rc, lines

    def test_fresh_run_then_second_run_skips_everything(self):
        rc, lines = self.run_main()
        self.assertEqual(rc, 0, lines)
        S = Stub.state
        self.assertEqual(len(S["cats"]), 5)
        self.assertEqual(len(S["qs"]), 20)
        self.assertTrue(all(t["status"] == "approved" for q in S["qs"].values() for t in q["tr"].values()))
        self.assertEqual(S["releases"], {"mk": 1, "en": 1})
        self.assertEqual(S["plan"], "family")
        # every quiz item is sent with its layer (ADR-0011)
        self.assertTrue(all(i["layer"] in (1, 2, 3) for q in S["qs"].values() for t in q["tr"].values() for i in t["quiz"]))
        self.assertEqual(len(S["profiles"]), 2)
        self.assertTrue(any("unlocked" in l for l in lines))
        before = len(Stub.requests)
        rc, lines2 = self.run_main()
        self.assertEqual(rc, 0, lines2)
        self.assertEqual(len(S["qs"]), 20)
        self.assertEqual(S["releases"], {"mk": 1, "en": 1})
        self.assertFalse(any(l.startswith("  [created]") for l in lines2), lines2)
        # the second run never writes content: no question, translation or source POST/PUT
        writes = [r for r in Stub.requests[before:] if r[0] in ("POST", "PUT") and r[1].startswith("/cms/") and "/releases/" not in r[1]]
        self.assertEqual(writes, [])

    def test_no_premium(self):
        rc, lines = self.run_main("--no-premium")
        self.assertEqual(rc, 0, lines)
        S = Stub.state
        self.assertEqual(S["plan"], "free")
        self.assertEqual(len(S["profiles"]), 1)  # the free plan allows one profile; the second is skipped, not fatal
        self.assertTrue(any("locked" in l for l in lines))
        self.assertEqual(self.run_main("--no-premium")[0], 0)

    def test_resumes_after_interruption(self):
        self.assertEqual(self.run_main()[0], 0)
        S = Stub.state
        qid = next(iter(S["qs"]))
        S["qs"][qid]["tr"]["en"]["status"] = "machine_draft"  # as if the earlier run stopped before approving
        rc, lines = self.run_main()
        self.assertEqual(rc, 0, lines)
        self.assertEqual(S["qs"][qid]["tr"]["en"]["status"], "approved")
        self.assertEqual(sum(1 for l in lines if l.startswith("  [created]")), 2, lines)  # check and approve only; the release content is unchanged

    def test_missing_admin_env_is_a_clean_error(self):
        self.env.pop("Identity__BootstrapAdmin__Password")
        err = io.StringIO()
        old, sys.stderr = sys.stderr, err
        try:
            self.assertEqual(self.run_main()[0], 1)
        finally:
            sys.stderr = old
        self.assertIn("BootstrapAdmin", err.getvalue())

    def test_secrets_are_not_printed(self):
        _, lines = self.run_main()
        text = "\n".join(lines)
        for secret in ("adminpw", sd.DEFAULT_FAMILY_PASSWORD, sd.DEFAULT_REVIEWER_PASSWORD, "abc123"):
            self.assertNotIn(secret, text)


class NoEnvProxy(unittest.TestCase):
    def test_env_proxy_is_ignored(self):
        import os, urllib.request
        os.environ["http_proxy"] = "http://proxy.invalid:3128"
        try:
            api = sd.Api("http://localhost:5000")
            handlers = [h for h in api._opener.handlers if isinstance(h, urllib.request.ProxyHandler)]
            self.assertTrue(all(not h.proxies for h in handlers))
        finally:
            del os.environ["http_proxy"]


if __name__ == "__main__":
    unittest.main()
