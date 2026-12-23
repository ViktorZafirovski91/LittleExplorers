"""Shared helpers: manifest, record builder, io. Standard library only."""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
MANIFEST_PATH = os.path.join(HERE, "..", "licences", "manifest.json")
HISTORY_BASE = "format conversion only; whitespace trimmed, wrapped lines joined, wording unchanged"
CODES = {"jigyasa-simple": "JS", "opentriviaqa": "OT", "boolq-mk": "BQ", "openbookqa-mk": "OB"}


def load_manifest(path=MANIFEST_PATH):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def read_text(path):
    """Read UTF-8 (BOM ok), fall back to cp1252 then latin-1 (some trivia files are not UTF-8)."""
    with open(path, "rb") as f:
        raw = f.read()
    for enc in ("utf-8-sig", "cp1252"):
        try:
            return raw.decode(enc)
        except UnicodeDecodeError:
            pass
    return raw.decode("latin-1")


def read_jsonl(path):
    out = []
    with open(path, encoding="utf-8-sig") as f:
        for n, line in enumerate(f, 1):
            line = line.strip()
            if line:
                try:
                    out.append(json.loads(line))
                except ValueError as e:
                    raise ValueError("%s line %d: %s" % (path, n, e))
    return out


def write_json(path, data):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
        f.write("\n")


def make_record(source_id, manifest, seq, question, category, original_id, content_type=None,
                answer=None, options=None, correct_index=None, passage=None,
                original_category=None, history=None):
    m = manifest["sources"][source_id]
    lang = m["language"]
    return {
        "id": "%s-%s-%06d" % (lang.upper(), CODES[source_id], seq),
        "language": lang,
        "contentType": content_type or m["contentType"],
        "question": question,
        "answer": answer,
        "options": options,
        "correctIndex": correct_index,
        "supportingPassage": passage,
        "category": category,
        "ageRange": None,
        "source": {
            "dataset": source_id, "originalId": str(original_id), "url": m.get("url"),
            "licence": m["licence"], "licenceUrl": m.get("licenceUrl"),
            "attribution": m.get("attribution"), "pack": m["pack"], "originalCategory": original_category,
        },
        "adaptationHistory": history or [HISTORY_BASE],
        "provenance": list(m.get("provenance", [])),
        "verified": False,
        "flags": [],
    }
