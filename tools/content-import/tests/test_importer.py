import json
import os
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))
from content_import import converters as C
from content_import.cli import main
from content_import.common import load_manifest, make_record, read_text
from content_import.quality import dedupe, screen, validate_record

M = load_manifest()


def w(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        f.write(text)


JS = json.dumps({"id": "js-1", "question": "Why is the sky blue?", "answer": "Blue light scatters more.", "topic": "physics"}) + "\n" + \
    json.dumps({"id": "js-2", "question": "Why is the sky blue??", "answer": "Same.", "topic": "physics"}) + "\n" + \
    json.dumps({"id": "js-3", "question": "How do worms help soil?", "answer": "", "topic": "biology"}) + "\n"
TRIVIA = "#Q Which animal is the largest?\n^ Blue whale\nA Elephant\nB Blue whale\nC Giraffe\nD Hippo\n\n#Q Bad one\n^ Missing\nA One\nB Two\n"
BOOLQ = json.dumps({"question": "дали небото е сино", "passage": "Небото е сино поради расејување.", "idx": 0, "label": 1}, ensure_ascii=False) + "\n"
OBQA = json.dumps({"id": "9-1", "query": "Што е сонце?", "choices": ["ѕвезда", "планета"], "gold": 0}, ensure_ascii=False) + "\n"


def jload(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


class Tests(unittest.TestCase):
    def test_jigyasa_keeps_text_and_flags_unverified(self):
        with tempfile.TemporaryDirectory() as d:
            p = os.path.join(d, "j.jsonl")
            w(p, JS)
            recs = C.convert_jigyasa(p, M)
        self.assertEqual(recs[0]["question"], "Why is the sky blue?")
        self.assertEqual(recs[0]["answer"], "Blue light scatters more.")
        self.assertEqual(recs[0]["id"], "EN-JS-000001")
        self.assertFalse(recs[0]["verified"])
        self.assertEqual(recs[0]["source"]["licence"], "Apache-2.0")

    def test_trivia_parse_and_correct_index(self):
        items = C.parse_trivia(TRIVIA)
        self.assertEqual(items[0][2][1], "Blue whale")
        with tempfile.TemporaryDirectory() as d:
            w(os.path.join(d, "categories", "animals"), TRIVIA)
            recs = C.convert_opentriviaqa(d, M, ("animals",))
        self.assertEqual(recs[0]["correctIndex"], 1)
        self.assertIsNone(recs[1]["correctIndex"])  # answer not among options
        self.assertEqual(recs[0]["source"]["pack"], "sharealike")

    def test_validation_catches_problems(self):
        with tempfile.TemporaryDirectory() as d:
            w(os.path.join(d, "categories", "animals"), TRIVIA)
            recs = C.convert_opentriviaqa(d, M, ("animals",))
        self.assertEqual(validate_record(recs[0], M), [])
        self.assertIn("correct index out of range", validate_record(recs[1], M))
        bad = dict(recs[0], verified=True)
        self.assertIn("verified must be false on import", validate_record(bad, M))

    def test_empty_answer_rejected_and_mk_needs_cyrillic(self):
        with tempfile.TemporaryDirectory() as d:
            p = os.path.join(d, "j.jsonl")
            w(p, JS)
            recs = C.convert_jigyasa(p, M)
            self.assertIn("empty answer", validate_record(recs[2], M))
            q = os.path.join(d, "b.jsonl")
            w(q, BOOLQ)
            b = C.convert_boolq_mk(q, M)
        self.assertEqual(validate_record(b[0], M), [])
        self.assertIs(b[0]["answer"], True)
        self.assertIn("UNVERIFIED", " ".join(b[0]["adaptationHistory"]))
        self.assertIn("Macedonian record has no Cyrillic question", validate_record(dict(b[0], question="latin"), M))

    def test_dedupe_exact_and_near(self):
        with tempfile.TemporaryDirectory() as d:
            p = os.path.join(d, "j.jsonl")
            w(p, JS)
            recs = C.convert_jigyasa(p, M)
        kept, rej = dedupe(recs)
        self.assertEqual(len(kept), 2)
        self.assertEqual(len(rej), 1)
        self.assertIn("duplicate", rej[0]["reason"])

    def test_screen_flags_without_editing(self):
        r = make_record("jigyasa-simple", M, 1, "Why do wars kill people?", "science", "x", answer="Because.")
        before = dict(r)
        screen([r])
        self.assertTrue(any(f.startswith("sensitive") for f in r["flags"]))
        self.assertEqual(r["question"], before["question"])

    def test_cli_end_to_end_quarantines_hold_and_separates_packs(self):
        with tempfile.TemporaryDirectory() as d:
            raw, out = os.path.join(d, "raw"), os.path.join(d, "out")
            w(os.path.join(raw, "jigyasa-simple", "jigyasa_simple.jsonl"), JS)
            w(os.path.join(raw, "opentriviaqa", "categories", "animals"), TRIVIA)
            w(os.path.join(raw, "boolq-mk", "boolq_test_mk.jsonl"), BOOLQ)
            w(os.path.join(raw, "openbookqa-mk", "openbookqa_test_mk.jsonl"), OBQA)
            self.assertEqual(main(["run", "--raw", raw, "--out", out]), 0)
            self.assertTrue(os.path.exists(os.path.join(out, "open", "questions-en-explanatory.json")))
            self.assertTrue(os.path.exists(os.path.join(out, "sharealike", "questions-en-multiple_choice.json")))
            self.assertTrue(os.path.exists(os.path.join(out, "sharealike", "questions-mk-boolean.json")))
            self.assertFalse(os.path.exists(os.path.join(out, "open", "questions-mk-multiple_choice.json")))
            self.assertFalse(os.path.exists(os.path.join(out, "sharealike", "questions-mk-multiple_choice.json")))
            held = jload(os.path.join(out, "quarantine", "hold-sources.json"))
            self.assertEqual(len(held), 1)
            self.assertEqual(main(["validate", "--out", out]), 0)
            attr = jload(os.path.join(out, "sharealike", "attribution.json"))
            self.assertEqual(sorted(a["dataset"] for a in attr), ["boolq-mk", "opentriviaqa"])
            # open pack must contain only cleared datasets
            op = jload(os.path.join(out, "open", "questions-en-explanatory.json"))
            self.assertTrue(all(r["source"]["dataset"] == "jigyasa-simple" for r in op))

    def test_excluded_sources_have_no_converter_or_pack(self):
        for sid, s in M["sources"].items():
            if s["status"] == "excluded":
                self.assertFalse([n for n in dir(C) if sid.replace("-", "_") in n.lower()])
                self.assertNotIn("pack", s)

    def test_age_band_and_macedonian_rules(self):
        r = make_record("boolq-mk", M, 1, "дали небото е сино", "general", 0, answer=True, passage="Небото.")
        self.assertIsNone(r["ageBand"])
        self.assertEqual(validate_record(r, M), [])
        r["ageBand"] = "8-10"
        self.assertEqual(validate_record(r, M), [])
        self.assertIn("ageBand missing", validate_record(dict(r, ageBand=None), M, require_band=True))
        r2 = make_record("boolq-mk", M, 2, "Што е сонце?", "general", 0, content_type="explanatory", answer="ѕвезда")
        self.assertIn("Macedonian content is yes/no only for now (PR 95 D3)", validate_record(r2, M))

    def test_safety_exclusion_gates_and_oak_absent(self):
        from content_import.quality import release_gates, safety_exclude
        a = make_record("jigyasa-simple", M, 1, "How do you light a campfire?", "survival", 1, answer="Use fire.")
        b = make_record("jigyasa-simple", M, 2, "Why do plants need sun?", "agriculture", 2, answer="Light.")
        c = make_record("jigyasa-simple", M, 3, "How to light a fire?", "science", 3, answer="Match.")
        keep, out = safety_exclude([a, b, c])
        self.assertEqual([x["id"] for x in keep], [b["id"], c["id"]])
        self.assertEqual(out[0]["record"]["id"], a["id"])
        d = make_record("jigyasa-simple", M, 5, "Do campfires and knives hurt? Are poisons treated?", "survival", 5, answer="x")
        self.assertEqual(len(safety_exclude([d])[1]), 1)
        self.assertEqual(a["question"], "How do you light a campfire?")
        names = [g["gate"] for g in release_gates([b, make_record("opentriviaqa", M, 4, "q?", "animals", 4, answer="x", options=["x", "y"], correct_index=0)])]
        self.assertIn("named_safety_reviewer_signoff", names)
        self.assertIn("lawyer_review_share_alike", names)
        self.assertFalse([k for k in M["sources"] if "oak" in k])

    def test_validate_requires_agriculture_and_survival_together(self):
        with tempfile.TemporaryDirectory() as d:
            r = make_record("jigyasa-simple", M, 1, "Why do plants need sun?", "agriculture", 1, answer="Light.")
            w(os.path.join(d, "open", "questions-en-explanatory.json"), json.dumps([r]))
            self.assertEqual(main(["validate", "--out", d]), 1)
            r2 = make_record("jigyasa-simple", M, 2, "Why is soil rich?", "survival", 2, answer="Humus.")
            w(os.path.join(d, "open", "questions-en-explanatory.json"), json.dumps([r, r2]))
            self.assertEqual(main(["validate", "--out", d]), 0)
            w(os.path.join(d, "sharealike", "questions-en-explanatory.json"), json.dumps([dict(r2, source=dict(r2["source"], pack="sharealike"))]))
            self.assertEqual(main(["validate", "--out", d]), 1)

    def test_run_writes_unsafe_and_gates(self):
        with tempfile.TemporaryDirectory() as d:
            raw, out = os.path.join(d, "raw"), os.path.join(d, "out")
            w(os.path.join(raw, "jigyasa_simple.jsonl"), JS)
            w(os.path.join(raw, "opentriviaqa", "categories", "animals"), TRIVIA)
            self.assertEqual(main(["run", "--raw", raw, "--out", out]), 0)
            self.assertTrue(os.path.exists(os.path.join(out, "rejected", "unsafe.json")))
            names = lambda p: [g["gate"] for g in jload(os.path.join(out, p, "release-gates.json"))]
            self.assertIn("lawyer_review_share_alike", names("sharealike"))
            self.assertNotIn("lawyer_review_share_alike", names("open"))
            lic = open(os.path.join(out, "sharealike", "LICENCE.txt"), encoding="utf-8").read()
            self.assertIn("CC BY-SA", lic)
            self.assertIn("OpenTriviaQA", lic)
            open_lic = open(os.path.join(out, "open", "LICENCE.txt"), encoding="utf-8").read()
            for bad in ("OpenTriviaQA", "BoolQ-MK", "CC BY-SA", "share-alike"):
                self.assertNotIn(bad, open_lic)

    def test_schema_is_valid_json(self):
        p = os.path.join(os.path.dirname(__file__), "..", "schema", "record.schema.json")
        with open(p, encoding="utf-8") as f:
            self.assertEqual(json.load(f)["type"], "object")

    def _good(self):
        return make_record("jigyasa-simple", M, 1, "Why is the sky blue?", "science", "a", answer="Scattered light.")

    def test_validate_catches_pack_and_licence_tampering(self):
        r = self._good()
        self.assertEqual(validate_record(r, M, expected_pack="open"), [])
        self.assertTrue(any("stored in" in e for e in validate_record(r, M, expected_pack="sharealike")))
        r2 = self._good()
        r2["source"]["pack"] = "quarantine"
        self.assertTrue(any("does not match" in e for e in validate_record(r2, M)))
        o = make_record("opentriviaqa", M, 1, "Which animal barks?", "animals", "c:1", answer="Dog", options=["Dog", "Cat"], correct_index=0)
        o["source"]["pack"] = "open"
        self.assertTrue(any("does not match" in e for e in validate_record(o, M)))
        r3 = self._good()
        r3["source"]["licence"] = "MIT"
        self.assertIn("licence differs from manifest", validate_record(r3, M))

    def test_validate_enforces_schema_required_and_types(self):
        for k in ("category", "adaptationHistory", "flags", "id", "question"):
            r = self._good()
            del r[k]
            self.assertTrue(validate_record(r, M), k)
        r = self._good()
        r["ageBand"] = "4-6"
        self.assertIn("ageBand must be null or one of 5-7, 8-10, 11-12", validate_record(r, M))
        r = make_record("opentriviaqa", M, 1, "Q one two three?", "animals", "c:1", options=[["x"], "y"], correct_index=0)
        self.assertIn("options must be a list of strings", validate_record(r, M))  # no crash on unhashable
        r = self._good()
        r["answer"] = "caf\u0092"
        self.assertIn("broken characters", validate_record(r, M))

    def test_dedupe_keeps_same_question_with_different_content(self):
        a = make_record("boolq-mk", M, 1, "\u0414\u0430\u043b\u0438 \u0435 \u0442\u043e\u0430 \u0442\u043e\u0447\u043d\u043e \u0441\u0435\u0433\u0430", "general", 1, answer=True, passage="\u043f\u0430\u0441\u0443\u0441 \u043e\u0434\u0430")
        b = make_record("boolq-mk", M, 2, a["question"], "general", 2, answer=False, passage="\u0434\u0440\u0443\u0433 \u043f\u0430\u0441\u0443\u0441")
        kept, rej = dedupe([a, b])
        self.assertEqual((len(kept), len(rej)), (2, 0))

    def test_trivia_wrapped_line_starting_with_capital_is_not_an_option(self):
        items = C.parse_trivia("#Q Which statement is right?\n^ B\nA first\nB second\nA third option wrapped\nC third\n")
        self.assertEqual(items[0][2], ["first", "second A third option wrapped", "third"])

    def test_validate_cli_handles_bad_files_and_cross_file_checks(self):
        with tempfile.TemporaryDirectory() as d:
            good = make_record("jigyasa-simple", M, 1, "Why is the sky blue?", "science", "a", answer="Scattered light.")
            w(os.path.join(d, "open", "questions-en-explanatory.json"), json.dumps([good, good]))
            w(os.path.join(d, "open", "questions-mk-boolean.json"), "not json")
            w(os.path.join(d, "open", "questions-en-boolean.json"), json.dumps({"a": 1}))
            w(os.path.join(d, "open", "questions-en-multiple_choice.json"), json.dumps([5, good]))
            self.assertEqual(main(["validate", "--out", d]), 1)
        mc = make_record("opentriviaqa", M, 1, "Which animal barks loudly?", "animals", "c:1", answer="Cat", options=["Dog", "Cat"], correct_index=0)
        self.assertIn("answer differs from options[correctIndex]", validate_record(mc, M))
        g = make_record("jigyasa-simple", M, 2, "Why is grass green?", "nature", "b", answer="Chlorophyll.")
        g["flags"] = [1]
        self.assertIn("flags must be a list of strings", validate_record(g, M))

    def test_trivia_question_starting_with_A_before_answer_is_question(self):
        items = C.parse_trivia("#Q Which is true?\nA wrapped question part\n^ B\nA one\nB two\n")
        self.assertEqual(items[0][0], "Which is true? A wrapped question part")
        self.assertEqual(items[0][2], ["one", "two"])

    def test_text_round_trips_and_bom_ok(self):
        with tempfile.TemporaryDirectory() as d:
            p = os.path.join(d, "j.jsonl")
            with open(p, "wb") as f:
                f.write(b"\xef\xbb\xbf" + json.dumps({"id": 1, "question": "Why  is it so?", "answer": "Because; ok.", "topic": "physics"}).encode())
            r = C.convert_jigyasa(p, M)[0]
        self.assertEqual((r["question"], r["answer"]), ("Why  is it so?", "Because; ok."))
        self.assertIn("ai_generated", r["provenance"])

    def test_cp1252_fallback_and_bad_category_rejected(self):
        with tempfile.TemporaryDirectory() as d:
            p = os.path.join(d, "t")
            with open(p, "wb") as f:
                f.write(b"it\x92s")
            self.assertEqual(read_text(p), "it\u2019s")
            with self.assertRaises(ValueError):
                C.convert_opentriviaqa(d, M, categories=("../x",))


if __name__ == "__main__":
    unittest.main()
