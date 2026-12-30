#!/usr/bin/env python3
"""Seed a LOCAL Little Explorers backend with demo data through its public HTTP API.

Python 3 standard library only. LOCAL USE ONLY: the script refuses every API host except
localhost, 127.0.0.1 and ::1 (there is deliberately no override). The demo content in
scripts/seed_data/demo_content.json is demo content, not for release, with no native Macedonian review.

Secrets come only from environment variables and are never printed:
  Identity__BootstrapAdmin__Email / Identity__BootstrapAdmin__Password   (the API's bootstrap Admin; required)
  DEMO_REVIEWER_PASSWORD, DEMO_FAMILY_PASSWORD                           (optional; documented local-only defaults)
  DEMO_OUTBOX_PATH or Identity__Email__OutboxPath                        (folder of the API's dev e-mail outbox)

Usage: python3 scripts/seed_demo.py [--api-url http://localhost:5000] [--no-premium] [--content FILE]
Re-running is safe: everything that exists is skipped.
"""
import argparse
import datetime
import json
import os
import re
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

ALLOWED_HOSTS = ("localhost", "127.0.0.1", "::1")
API_PREFIX = "/api/v1"
DEFAULT_CONTENT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "seed_data", "demo_content.json")
REVIEWER_EMAIL = "reviewer@example.test"
FAMILY_EMAIL = "demo@example.test"
# Local-only demo credentials. They guard nothing real; the localhost guard keeps them off shared servers.
DEFAULT_REVIEWER_PASSWORD = "Demo-Reviewer-Pass-123!"
DEFAULT_FAMILY_PASSWORD = "Demo-Family-Pass-123!"
FAMILY_PIN = "1234"
POLICY_VERSION = "demo"
PROFILES = [
    {"displayName": "Demo A", "avatar": "fox", "ageBand": "5-7", "appLanguage": "mk", "learningLanguage": "mk"},
    {"displayName": "Demo B", "avatar": "owl", "ageBand": "8-10", "appLanguage": "en", "learningLanguage": "en"},
]
LANGS = ("mk", "en")
AGE_BANDS = ("5-7", "8-10", "11-12")


class SeedError(Exception):
    """Expected failure with a message safe to print (never contains secrets)."""


# ---------------------------------------------------------------- localhost guard

def check_local_url(raw):
    """Return (scheme, host, port) when raw points at the local machine, else raise SeedError.

    The hostname is compared exactly after parsing. Userinfo, backslashes, whitespace and any '@' are
    rejected outright, so lookalikes such as localhost.evil.com, http://localhost@evil.com and
    http://evil.com\\@localhost cannot slip through.
    """
    if not isinstance(raw, str) or not raw or any(c in raw for c in "\\@ \t\r\n") or any(ord(c) < 32 for c in raw):
        raise SeedError("Refusing to run: the API URL is empty or contains forbidden characters.")
    try:
        parts = urllib.parse.urlsplit(raw)
        host = parts.hostname
        port = parts.port
    except ValueError:
        raise SeedError("Refusing to run: the API URL cannot be parsed.") from None
    if parts.scheme not in ("http", "https") or parts.username is not None or parts.password is not None:
        raise SeedError("Refusing to run: the API URL must be http(s) without credentials.")
    if host not in ALLOWED_HOSTS:
        raise SeedError("Refusing to run: the API host must be exactly localhost, 127.0.0.1 or ::1 "
                        "(demo accounts and a fixed password must never reach a shared server).")
    return parts.scheme, host, port


def base_url(raw):
    """Validated base URL ending in /api/v1, rebuilt from the parsed parts (not from the raw text)."""
    scheme, host, port = check_local_url(raw)
    netloc = f"[{host}]" if ":" in host else host
    if port is not None:
        netloc += f":{port}"
    return f"{scheme}://{netloc}{API_PREFIX}"


# ---------------------------------------------------------------- content validation

def validate_content(data):
    """Check the demo data file offline against the rules the API enforces. Returns the data or raises SeedError."""
    def fail(msg):
        raise SeedError(f"Demo content invalid: {msg}")

    if not isinstance(data, dict):
        fail("top level must be an object")
    if "not for release" not in str(data.get("notice", "")).lower():
        fail("the 'notice' must say the content is not for release")
    cats = data.get("categories")
    qs = data.get("questions")
    if not isinstance(cats, list) or not cats or not isinstance(qs, list) or not qs:
        fail("categories and questions are required")
    slugs = set()
    for c in cats:
        slug = c.get("slug", "")
        if slug in slugs or not re.fullmatch(r"[a-z0-9-]{1,64}", slug):
            fail(f"bad or duplicate category slug {slug!r}")
        slugs.add(slug)
        if not isinstance(c.get("sortOrder"), int):
            fail(f"category {slug} needs an integer sortOrder")
        for lang in LANGS:
            n = c.get("names", {}).get(lang, "")
            if not n.strip() or len(n) > 100:
                fail(f"category {slug} needs a {lang} name (max 100 characters)")
    titles = set()
    for q in qs:
        mk = q.get("mk", {})
        title = mk.get("title", "")
        if not title or title in titles:
            fail(f"missing or duplicate Macedonian title {title!r}")
        titles.add(title)
        where = f"question {title!r}"
        if q.get("category") not in slugs:
            fail(f"{where}: unknown category")
        bands = q.get("ageBands")
        if not bands or len(set(bands)) != len(bands) or any(b not in AGE_BANDS for b in bands):
            fail(f"{where}: ageBands must be a non-empty subset of {AGE_BANDS}")
        if not isinstance(q.get("isFree"), bool):
            fail(f"{where}: isFree must be true or false")
        tags = q.get("tags", [])
        if len(tags) > 10 or len({t.lower() for t in tags}) != len(tags) or any(not t.strip() or len(t) > 32 or "," in t for t in tags):
            fail(f"{where}: bad tags")
        src = q.get("source", {})
        if not src.get("citation", "").strip() or len(src["citation"]) > 500:
            fail(f"{where}: a source citation is required (max 500 characters)")
        url = src.get("url")
        if url is not None and (len(url) > 500 or urllib.parse.urlsplit(url).scheme not in ("http", "https")):
            fail(f"{where}: source url must be http(s)")
        for lang in LANGS:
            _validate_translation(q.get(lang), f"{where} [{lang}]", fail)
        _validate_quiz_parity(q["mk"].get("quiz", []), q["en"].get("quiz", []), where, fail)
    if not any(q["isFree"] for q in qs) or all(q["isFree"] for q in qs):
        fail("the demo needs both free and premium questions")
    if {b for q in qs for b in q["ageBands"]} != set(AGE_BANDS):
        fail("the demo needs questions in all three age bands")
    if not re.fullmatch(r"\d{4}-\d{2}-\d{2}", str(data.get("sourceDateChecked", ""))):
        fail("sourceDateChecked must be YYYY-MM-DD")
    return data


def _validate_translation(t, where, fail):
    if not isinstance(t, dict):
        fail(f"{where}: missing")
    limits = {"title": 200, "shortAnswer": 500, "level5To7": 2000, "level8To10": 2000, "level11To12": 2000}
    for key, limit in limits.items():
        v = t.get(key, "")
        if not isinstance(v, str) or not v.strip() or len(v) > limit:
            fail(f"{where}: {key} is required (max {limit} characters)")
    obj = t.get("learningObjective", "")
    if not obj.strip() or len(obj) > 500:
        fail(f"{where}: learningObjective is required (max 500 characters)")
    quiz = t.get("quiz", [])
    if not 2 <= len(quiz) <= 3:
        fail(f"{where}: a quiz of 2-3 items is required")
    _validate_layers(t, where, fail)
    for item in quiz:
        layer = item.get("layer")
        if not isinstance(layer, int) or isinstance(layer, bool) or not 1 <= layer <= 3:
            fail(f"{where}: every quiz item needs a layer from 1 to 3")
        opts = item.get("options", [])
        n = len(opts)
        if item.get("kind") not in ("multiple_choice", "true_false"):
            fail(f"{where}: quiz kind must be multiple_choice or true_false")
        if not item.get("prompt", "").strip() or len(item["prompt"]) > 300:
            fail(f"{where}: quiz prompt is required (max 300 characters)")
        if (n != 2) if item["kind"] == "true_false" else not 2 <= n <= 4:
            fail(f"{where}: wrong number of quiz options")
        if any(not str(o).strip() for o in opts):
            fail(f"{where}: empty quiz option")
        ci = item.get("correctIndex")
        if not isinstance(ci, int) or isinstance(ci, bool) or not 0 <= ci < n:
            fail(f"{where}: quiz correctIndex out of range")


def _sentences(text):
    return {re.sub(r"\W+", " ", s).strip().lower() for s in re.split(r"[.!?]+", text) if s.strip()}


def _validate_layers(t, where, fail):
    """ADR-0011: the three texts are layers 1, 2, 3 and each ADDS to the ones below, so no sentence may repeat across layers."""
    layers = [t["level5To7"], t["level8To10"], t["level11To12"]]
    seen = {}
    for n, text in enumerate(layers, 1):
        for s in _sentences(text):
            if s in seen and seen[s] != n:
                fail(f"{where}: layer {n} repeats a sentence of layer {seen[s]}; each layer must add new information")
            seen[s] = n
    if len({re.sub(r"\W+", " ", x).strip().lower() for x in layers}) != 3:
        fail(f"{where}: the three layers must differ")
    quiz = t.get("quiz", [])
    if not any(isinstance(i, dict) and i.get("layer") == 1 for i in quiz):
        fail(f"{where}: the quiz needs at least one layer-1 item")


def _validate_quiz_parity(mk, en, where, fail):
    """The server's automatic check rejects a translation whose quiz shape differs from the source."""
    if len(mk) != len(en):
        fail(f"{where}: MK and EN quizzes differ in length")
    for a, b in zip(mk, en):
        if (a["kind"], len(a["options"]), a["correctIndex"], a["layer"]) != (b["kind"], len(b["options"]), b["correctIndex"], b["layer"]):
            fail(f"{where}: MK and EN quiz items differ in kind, option count, correct answer or layer")


def load_content(path):
    try:
        with open(path, encoding="utf-8") as f:
            data = json.load(f)
    except (OSError, ValueError) as e:
        raise SeedError(f"Cannot read demo content {path}: {type(e).__name__}") from None
    return validate_content(data)


# ---------------------------------------------------------------- HTTP

class _NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):  # a redirect could carry the token to another host
        return None


class Api:
    """Minimal JSON client. Never logs request bodies or tokens."""

    def __init__(self, base, sleep=time.sleep):
        self.base = base
        self._sleep = sleep
        self._opener = urllib.request.build_opener(urllib.request.ProxyHandler({}), _NoRedirect)  # never use env proxies: tokens and passwords stay on this machine

    def call(self, method, path, body=None, token=None, retries=4):
        """Return (status, parsed_json_or_None)."""
        data = None if body is None else json.dumps(body).encode("utf-8")
        for attempt in range(retries + 1):
            req = urllib.request.Request(self.base + path, data=data, method=method)
            req.add_header("Accept", "application/json")
            if data is not None:
                req.add_header("Content-Type", "application/json")
            if token:
                req.add_header("Authorization", "Bearer " + token)
            try:
                with self._opener.open(req, timeout=30) as resp:
                    status, raw = resp.status, resp.read()
            except urllib.error.HTTPError as e:
                status, raw = e.code, e.read()
            except urllib.error.URLError as e:
                raise SeedError(f"Cannot reach the API at {self.base} ({type(e.reason).__name__}). Is it running?") from None
            if status == 429 and attempt < retries:  # auth endpoints are rate limited per minute
                self._sleep(15)
                continue
            try:
                return status, (json.loads(raw) if raw else None)
            except ValueError:
                return status, None
        raise AssertionError("unreachable")

    def need(self, ok, method, path, body=None, token=None):
        status, js = self.call(method, path, body, token)
        if status not in ok:
            raise SeedError(f"{method} {path} failed with HTTP {status}{_problem(js)}")
        return status, js


def _problem(js):
    if isinstance(js, dict):
        msg = js.get("detail") or js.get("title")
        if msg:
            return f": {str(msg)[:200]}"
    return ""


def login(api, email, password):
    """Return a bearer token or None when sign-in is refused."""
    status, js = api.call("POST", "/auth/login", {"email": email, "password": password})
    if status == 200 and isinstance(js, dict) and js.get("accessToken"):
        return js["accessToken"]
    return None


# ---------------------------------------------------------------- steps

class Seeder:
    def __init__(self, api, content, env, no_premium=False, out=print):
        self.api, self.content, self.env, self.no_premium, self.out = api, content, env, no_premium, out
        self.stats = {"created": 0, "skipped": 0}

    def log(self, kind, msg):
        self.stats["created" if kind == "created" else "skipped"] += 1
        self.out(f"  [{kind}] {msg}")

    # -- staff
    def staff(self):
        self.out("Staff")
        email, pw = self.env.get("Identity__BootstrapAdmin__Email"), self.env.get("Identity__BootstrapAdmin__Password")
        if not email or not pw:
            raise SeedError("Set Identity__BootstrapAdmin__Email and Identity__BootstrapAdmin__Password "
                            "(the same values the API was started with).")
        self.admin = login(self.api, email, pw)
        if not self.admin:
            raise SeedError("Admin sign-in failed. Check the bootstrap Admin e-mail and password.")
        rpw = self.env.get("DEMO_REVIEWER_PASSWORD") or DEFAULT_REVIEWER_PASSWORD
        status, js = self.api.call("POST", "/admin/staff", {"email": REVIEWER_EMAIL, "password": rpw, "roles": ["Reviewer"]}, self.admin)
        if status == 201:
            self.log("created", f"Reviewer {REVIEWER_EMAIL}")
        elif status == 409:
            self.log("skipped", f"Reviewer {REVIEWER_EMAIL} exists")
        else:
            raise SeedError(f"Creating the Reviewer failed with HTTP {status}{_problem(js)}")
        self.reviewer = login(self.api, REVIEWER_EMAIL, rpw)
        if not self.reviewer:
            raise SeedError("Reviewer sign-in failed (an existing reviewer account may use another password; "
                            "set DEMO_REVIEWER_PASSWORD).")

    # -- categories
    def categories(self):
        self.out("Categories")
        _, existing = self.api.need((200,), "GET", "/cms/categories", token=self.admin)
        by_slug = {c["slug"]: c for c in existing}
        self.cat_ids = {}
        for c in self.content["categories"]:
            have = by_slug.get(c["slug"])
            if have is None:
                _, js = self.api.need((201,), "POST", "/cms/categories", {"slug": c["slug"], "sortOrder": c["sortOrder"]}, self.admin)
                cid, names = js["id"], {}
                self.log("created", f"category {c['slug']}")
            else:
                cid, names = have["id"], have.get("names") or {}
                self.log("skipped", f"category {c['slug']} exists")
            self.cat_ids[c["slug"]] = cid
            for lang in LANGS:
                if lang not in names:
                    self.api.need((204,), "PUT", f"/cms/categories/{cid}/translations/{lang}", {"name": c["names"][lang]}, self.admin)
                    self.log("created", f"category {c['slug']} name [{lang}]")

    # -- questions
    def questions(self):
        self.out("Questions")
        _, listed = self.api.need((200,), "GET", "/cms/questions?includeArchived=true", token=self.admin)
        by_title = {}
        for q in listed:
            for t in q["translations"]:
                if t["locale"] == "mk":
                    by_title[t["title"]] = q["id"]
        for q in self.content["questions"]:
            self._question(q, by_title.get(q["mk"]["title"]))

    def _question(self, q, qid):
        label = q["mk"]["title"][:40]
        if qid is None:
            meta = {"categoryId": self.cat_ids[q["category"]], "tags": q.get("tags", []), "ageBands": q["ageBands"], "isFree": q["isFree"]}
            _, js = self.api.need((201,), "POST", "/cms/questions", meta, self.admin)
            qid = js["id"]
            self.log("created", f"question {label}")
        _, detail = self.api.need((200,), "GET", f"/cms/questions/{qid}", token=self.admin)
        # Sources first: adding one later would send approved translations back to review.
        if not detail["sources"]:
            src = q["source"]
            body = {"citation": src["citation"], "url": src.get("url"), "dateChecked": self.content["sourceDateChecked"]}
            self.api.need((201,), "POST", f"/cms/questions/{qid}/sources", body, self.admin)
            self.log("created", f"source for {label}")
        have = {t["locale"]: t for t in detail["translations"]}
        for lang in LANGS:
            t = have.get(lang)
            if t is None:
                self.api.need((200,), "PUT", f"/cms/questions/{qid}/translations/{lang}", _translation_body(q[lang], lang), self.admin)
                self.log("created", f"translation [{lang}] {label}")
                status = "machine_draft"
            else:
                status = t["status"]
            # Author = Admin, check + approve = the second user, so the independence rule is met honestly.
            if status == "machine_draft":
                self.api.need((200,), "POST", f"/cms/questions/{qid}/translations/{lang}/check", token=self.reviewer)
                status = "founder_checked"
                self.log("created", f"checked [{lang}] {label}")
            if status == "founder_checked":
                self.api.need((200,), "POST", f"/cms/questions/{qid}/translations/{lang}/approve", token=self.reviewer)
                self.log("created", f"approved [{lang}] {label}")
            elif t is not None:
                self.log("skipped", f"[{lang}] {label} already approved")

    # -- releases
    def releases(self):
        self.out("Releases")
        for lang in LANGS:
            status, js = self.api.call("POST", f"/cms/releases/{lang}", token=self.admin)
            if status == 200:
                self.log("created", f"release [{lang}] version {js.get('version')}")
            elif status == 409 and "nothing has changed" in _problem(js).lower():
                self.log("skipped", f"release [{lang}] up to date")
            else:
                raise SeedError(f"Publishing the {lang} release failed with HTTP {status}{_problem(js)}")

    # -- family
    def family(self):
        self.out("Demo family")
        fpw = self.env.get("DEMO_FAMILY_PASSWORD") or DEFAULT_FAMILY_PASSWORD
        token = login(self.api, FAMILY_EMAIL, fpw)
        if token:
            self.log("skipped", f"family {FAMILY_EMAIL} exists")
        else:
            token = self._register(fpw)
        self.family_token = token
        status, _ = self.api.call("PUT", "/family/pin", {"pin": FAMILY_PIN}, token)
        if status == 204:
            self.log("created", "parent PIN")
        elif status == 403:
            self.log("skipped", "parent PIN already set")
        else:
            raise SeedError(f"Setting the parent PIN failed with HTTP {status}")
        if not self.no_premium:
            self._grant(token)
        else:
            self.log("skipped", "Family plan grant (--no-premium)")
        self._profiles(token)

    def outbox_dir(self):
        return self.env.get("DEMO_OUTBOX_PATH") or self.env.get("Identity__Email__OutboxPath")

    def _latest_mail(self):
        """(userId, code) from the newest outbox mail to the demo family, or (None, None)."""
        d = self.outbox_dir()
        if not d or not os.path.isdir(d):
            return None, None
        found = (None, None)
        for name in sorted(os.listdir(d)):  # file names start with a UTC timestamp
            try:
                with open(os.path.join(d, name), encoding="utf-8") as f:
                    text = f.read()
            except OSError:
                continue
            if f"To: {FAMILY_EMAIL}\n" not in text:
                continue
            uid = re.search(r"^userId: ([0-9a-fA-F-]{36})$", text, re.M)
            code = re.search(r"^code: (\S+)$", text, re.M)
            if uid:
                found = (uid.group(1), code.group(1) if code else found[1])
        return found

    def _register(self, fpw):
        if not self.outbox_dir():
            raise SeedError("The demo family e-mail is confirmed from the API's dev outbox folder. "
                            "Set DEMO_OUTBOX_PATH (or Identity__Email__OutboxPath) to the folder the API writes to.")
        self.api.need((202,), "POST", "/auth/register", {"email": FAMILY_EMAIL, "password": fpw, "acceptTerms": True, "policyVersion": POLICY_VERSION})
        uid, code = self._latest_mail()
        if not uid or not code:
            raise SeedError("No confirmation e-mail for the demo family found in the outbox folder.")
        self.api.need((204,), "POST", "/auth/confirm-email", {"userId": uid, "code": code})
        self.log("created", f"family {FAMILY_EMAIL} registered and confirmed")
        token = login(self.api, FAMILY_EMAIL, fpw)
        if not token:
            raise SeedError("Demo family sign-in failed after registration.")
        return token

    def _grant(self, token):
        _, ent = self.api.need((200,), "GET", "/billing/entitlement", token=token)
        if ent.get("plan") in ("family", "premium"):
            self.log("skipped", f"plan already {ent['plan']}")
            return
        uid, _ = self._latest_mail()
        if not uid:
            raise SeedError("The family id is needed for the grant and is read from the outbox folder (DEMO_OUTBOX_PATH). "
                            "Use --no-premium to skip the grant.")
        expires = (datetime.datetime.now(datetime.timezone.utc) + datetime.timedelta(days=4 * 365)).strftime("%Y-%m-%dT%H:%M:%SZ")
        self.api.need((201,), "POST", f"/billing/admin/families/{uid}/grants",
                      {"plan": "Family", "source": "manual", "reason": "demo", "expiresAt": expires}, self.admin)
        self.log("created", "Family plan grant")

    def _profiles(self, token):
        _, have = self.api.need((200,), "GET", "/profiles", token=token)
        names = {p["displayName"] for p in have}
        for p in PROFILES:
            if p["displayName"] in names:
                self.log("skipped", f"profile {p['displayName']} exists")
                continue
            status, js = self.api.call("POST", "/profiles", p, token)
            if status == 201:
                self.log("created", f"profile {p['displayName']}")
            elif status == 409:  # plan limit (free plan allows 1 profile)
                self.log("skipped", f"profile {p['displayName']}: plan limit reached{_problem(js)}")
            else:
                raise SeedError(f"Creating profile {p['displayName']} failed with HTTP {status}{_problem(js)}")

    # -- summary
    def verify(self):
        self.out("Check")
        for lang in LANGS:
            status, js = self.api.call("GET", f"/content/releases/{lang}/latest")
            n = len(js["questions"]) if status == 200 and isinstance(js, dict) else 0
            self.out(f"  anonymous catalog [{lang}]: HTTP {status}, {n} question(s)")
        status, _ = self.api.call("GET", "/content/releases/mk/latest/full", token=self.family_token)
        self.out(f"  premium text for the demo family: HTTP {status} ({'unlocked' if status == 200 else 'locked' if status == 403 else 'unexpected'})")

    def run(self):
        self.staff()
        self.categories()
        self.questions()
        self.releases()
        self.family()
        self.verify()
        self.out(f"Done: {self.stats['created']} created, {self.stats['skipped']} skipped.")
        self.out("Note: demo releases cannot be deleted through the API; reset the local database to remove them.")


def _translation_body(t, lang):
    return {
        "title": t["title"], "shortAnswer": t["shortAnswer"], "level5To7": t["level5To7"], "level8To10": t["level8To10"],
        "level11To12": t["level11To12"], "learningObjective": t["learningObjective"], "quiz": t["quiz"],
        "method": "original" if lang == "mk" else "machine_edited",
        "engine": None if lang == "mk" else "demo-hand-written",
    }


def main(argv=None, env=None, out=print):
    ap = argparse.ArgumentParser(description="Seed a local Little Explorers backend with demo data (local use only).")
    ap.add_argument("--api-url", default="http://localhost:5000", help="API origin, localhost only (default %(default)s)")
    ap.add_argument("--no-premium", action="store_true", help="do not grant the demo family a Family plan (tests the premium lock)")
    ap.add_argument("--content", default=DEFAULT_CONTENT, help="demo content JSON (default: scripts/seed_data/demo_content.json)")
    args = ap.parse_args(argv)
    env = os.environ if env is None else env
    try:
        base = base_url(args.api_url.rstrip("/"))  # the guard runs before anything else, before any request
        content = load_content(args.content)
        Seeder(Api(base), content, env, args.no_premium, out).run()
    except SeedError as e:
        print(str(e), file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
