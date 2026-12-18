"""Dedupe, screening and validation. No text is ever edited."""
import re

SENSITIVE = ["kill", "murder", "suicide", "sex", "porn", "nude", "drug", "cocaine", "heroin", "alcohol", "beer", "wine",
             "vodka", "cigarette", "gun", "rifle", "bomb", "terror", "rape", "torture", "genocide", "holocaust",
             "slave", "blood", "naked", "weapon", "war crime"]
MOJIBAKE = ("\ufffd", "Ã", "â€")


def norm(text):
    t = re.sub(r"[^\w\s]", " ", (text or "").lower())
    return re.sub(r"\s+", " ", t).strip()


def shingles(text, n=3):
    w = norm(text).split()
    return set(" ".join(w[i:i + n]) for i in range(max(1, len(w) - n + 1))) if w else set()


def dedupe(records, threshold=0.9):
    """Exact normalised match, then near match by shingle Jaccard >= threshold (same language only)."""
    kept, rejected, seen, sh = [], [], {}, []
    for r in records:
        key = (r["language"], norm(r["question"]))
        if key in seen:
            rejected.append({"record": r, "reason": "duplicate of " + seen[key]})
            continue
        s = shingles(r["question"])
        dup = None
        if len(s) >= 3:
            for rid, lang, other in sh:
                if lang == r["language"] and other and len(s & other) / float(len(s | other)) >= threshold:
                    dup = rid
                    break
        if dup:
            rejected.append({"record": r, "reason": "near-duplicate of " + dup})
            continue
        seen[key] = r["id"]
        sh.append((r["id"], r["language"], s))
        kept.append(r)
    return kept, rejected


def screen(records):
    """Add flags for human review. English keywords only; Macedonian is not screened (documented)."""
    for r in records:
        text = norm(" ".join(filter(None, [r["question"], str(r.get("answer") or ""), " ".join(r.get("options") or [])])))
        words = set(text.split())
        flags = [("sensitive:" + k) for k in SENSITIVE if (k in words or (" " in k and k in text))] if r["language"] == "en" else []
        if r["language"] == "mk":
            flags = ["not_screened:mk"]
        r["flags"] = flags
    return records


def validate_record(r, manifest):
    errs = []
    for k in ("id", "language", "contentType", "question", "source", "verified"):
        if k not in r or r[k] in (None, ""):
            if k != "verified":
                errs.append("missing " + k)
    if r.get("verified") is not False:
        errs.append("verified must be false on import")
    if r.get("language") not in ("en", "mk"):
        errs.append("bad language")
    if r.get("contentType") not in ("explanatory", "multiple_choice", "boolean"):
        errs.append("bad contentType")
    q = r.get("question") or ""
    if any(m in q or m in str(r.get("answer") or "") for m in MOJIBAKE):
        errs.append("broken characters")
    ct = r.get("contentType")
    if ct == "explanatory" and not (isinstance(r.get("answer"), str) and r["answer"].strip()):
        errs.append("empty answer")
    if ct == "multiple_choice":
        o, ci = r.get("options") or [], r.get("correctIndex")
        if len(o) < 2:
            errs.append("fewer than 2 options")
        if not isinstance(ci, int) or not (0 <= ci < len(o)):
            errs.append("correct index out of range")
        if len(set(o)) != len(o):
            errs.append("duplicate options")
    if ct == "boolean":
        if not isinstance(r.get("answer"), bool):
            errs.append("boolean answer missing")
        if not (r.get("supportingPassage") or "").strip():
            errs.append("missing supporting passage")
    if r.get("language") == "mk" and q and not re.search("[\u0400-\u04FF]", q):
        errs.append("Macedonian record has no Cyrillic question")
    src = r.get("source") or {}
    m = manifest["sources"].get(src.get("dataset"))
    if not m:
        errs.append("source not in manifest")
    elif m["status"] in ("hold", "excluded") and src.get("pack") != "quarantine":
        errs.append("source status %s but not quarantined" % m["status"])
    for k in ("originalId", "licence"):
        if not src.get(k):
            errs.append("source." + k + " missing")
    return errs
