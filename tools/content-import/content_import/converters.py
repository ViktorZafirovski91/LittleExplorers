"""Per-dataset converters. They change format only and never reword text."""
import glob
import os
import re

from .common import HISTORY_BASE, make_record, read_jsonl, read_text

JIGYASA_CATEGORY = {"physics": "science", "chemistry": "science", "biology": "nature",
                    "astronomy": "space", "earth science": "nature", "modern technology": "technology"}
TRIVIA_CATEGORY = {"animals": "animals", "geography": "geography", "science-technology": "science",
                   "for-kids": "general", "general": "general"}
DEFAULT_TRIVIA = ("animals", "geography", "science-technology", "for-kids")


def convert_jigyasa(path, manifest, start=1):
    recs = []
    for i, row in enumerate(read_jsonl(path)):
        q, a = (row.get("question") or "").strip(), (row.get("answer") or "").strip()
        topic = (row.get("topic") or "").strip()
        recs.append(make_record("jigyasa-simple", manifest, start + i, q, JIGYASA_CATEGORY.get(topic.lower(), "science"),
                                row.get("id", i), answer=a, original_category=topic))
    return recs


def parse_trivia(text):
    """OpenTriviaQA format: '#Q question', '^ correct', then 'A option' lines."""
    items = []
    for block in re.split(r"\n\s*\n", text):
        lines = [l.rstrip("\r") for l in block.strip().split("\n") if l.strip()]
        if not lines or not lines[0].startswith("#Q"):
            continue
        q = lines[0][2:].strip()
        correct, options = None, []
        for l in lines[1:]:
            if l.startswith("^"):
                correct = l[1:].strip()
            elif correct is not None and len(l) > 1 and l[1] == " " and l[0] == chr(ord("A") + len(options)):
                options.append(l[2:].strip())
            elif options:  # continuation of the previous option text
                options[-1] += " " + l.strip()
            else:
                q += " " + l.strip()
        items.append((q, correct, options))
    return items


def convert_opentriviaqa(raw_dir, manifest, categories=DEFAULT_TRIVIA, start=1):
    recs, n = [], start
    for cat in categories:
        if not re.fullmatch(r"[A-Za-z0-9_-]+", cat):
            raise ValueError("bad trivia category name: %r" % cat)
        path = os.path.join(raw_dir, "categories", cat)
        if not os.path.exists(path):
            path = os.path.join(raw_dir, cat)
        if not os.path.exists(path):
            continue
        for idx, (q, correct, options) in enumerate(parse_trivia(read_text(path)), 1):
            ci = options.index(correct) if correct in options else None
            recs.append(make_record("opentriviaqa", manifest, n, q, TRIVIA_CATEGORY.get(cat, "general"),
                                    "%s:%d" % (cat, idx), answer=correct, options=options, correct_index=ci,
                                    original_category=cat))
            n += 1
    return recs


def convert_boolq_mk(path, manifest, start=1):
    recs = []
    for i, row in enumerate(read_jsonl(path)):
        label = row.get("label")
        ans = True if label in (1, True) else False if label in (0, False) else None
        recs.append(make_record("boolq-mk", manifest, start + i, (row.get("question") or "").strip(), "general",
                                row.get("idx", i), answer=ans, passage=(row.get("passage") or "").strip(),
                                history=[HISTORY_BASE,
                                         "label 1 read as yes, 0 as no (card does not define it; UNVERIFIED)",
                                         "source text is machine translated (Google Translate) per dataset card"]))
    return recs


def convert_openbookqa_mk(path, manifest, start=1):
    recs = []
    for i, row in enumerate(read_jsonl(path)):
        ch = row.get("choices") or []
        gold = row.get("gold")
        ans = ch[gold] if isinstance(gold, int) and 0 <= gold < len(ch) else None
        recs.append(make_record("openbookqa-mk", manifest, start + i, (row.get("query") or "").strip(), "science",
                                row.get("id", i), answer=ans, options=ch, correct_index=gold))
    return recs
