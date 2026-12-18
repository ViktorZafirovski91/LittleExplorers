import json
import os
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))
from content_import import converters as C
from content_import.cli import main
from content_import.common import load_manifest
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
        r = C.convert_jigyasa.__globals__["make_record"]("jigyasa-simple", M, 1, "Why do wars kill people?", "science", "x", answer="Because.")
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
            held = json.load(open(os.path.join(out, "quarantine", "hold-sources.json"), encoding="utf-8"))
            self.assertEqual(len(held), 1)
            self.assertEqual(main(["validate", "--out", out]), 0)
            attr = json.load(open(os.path.join(out, "sharealike", "attribution.json"), encoding="utf-8"))
            self.assertEqual(sorted(a["dataset"] for a in attr), ["boolq-mk", "opentriviaqa"])
            # open pack must contain only cleared datasets
            op = json.load(open(os.path.join(out, "open", "questions-en-explanatory.json"), encoding="utf-8"))
            self.assertTrue(all(r["source"]["dataset"] == "jigyasa-simple" for r in op))

    def test_excluded_sources_have_no_converter_or_pack(self):
        for sid, s in M["sources"].items():
            if s["status"] == "excluded":
                self.assertNotIn(sid, C.__dict__)
                self.assertNotIn("pack", s)

    def test_schema_is_valid_json(self):
        p = os.path.join(os.path.dirname(__file__), "..", "schema", "record.schema.json")
        self.assertEqual(json.load(open(p))["type"], "object")


if __name__ == "__main__":
    unittest.main()
