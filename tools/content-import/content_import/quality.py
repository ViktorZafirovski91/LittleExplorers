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


def _extra(r):
    """What besides the question tells two records apart (answer, options, passage)."""
    return norm(" ".join([str(r.get("answer") or ""), " ".join(r.get("options") or []), r.get("supportingPassage") or ""]))


def dedupe(records, threshold=0.9):
    """Exact match on question plus answer/options/passage, then near match by shingle Jaccard >= threshold.

    Same language only. Explanatory records compare the question alone for near matches; the others also
    need the same answer/options/passage, so repeated generic questions with different content are kept.
    Uses an inverted shingle index, so cost follows shared shingles, not n squared.
    """
    kept, rejected, seen, index, info = [], [], {}, {}, []
    for r in records:
        extra = _extra(r)
        key = (r["language"], norm(r["question"]), extra)
        if key in seen:
            rejected.append({"record": r, "reason": "duplicate of " + seen[key]})
            continue
        s = shingles(r["question"])
        dup = None
        if len(s) >= 3:
            counts = {}
            for sh in s:
                for i in index.get(sh, ()):
                    counts[i] = counts.get(i, 0) + 1
            for i, c in sorted(counts.items()):
                rid, lang, other, oextra, oct_ = info[i]
                if lang != r["language"]:
                    continue
                if (r["contentType"] != "explanatory" or oct_ != "explanatory") and oextra != extra:
                    continue
                if c / float(len(s) + len(other) - c) >= threshold:
                    dup = rid
                    break
        if dup:
            rejected.append({"record": r, "reason": "near-duplicate of " + dup})
            continue
        seen[key] = r["id"]
        info.append((r["id"], r["language"], s, extra, r["contentType"]))
        for sh in s:
            index.setdefault(sh, []).append(len(info) - 1)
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
        r["flags"] = flags + ["provenance:" + p for p in r.get("provenance", [])]
    return records


AGE_BANDS = (None, "5-7", "8-10", "11-12")
# PR 95 D7: agriculture and survival launch together; risky items are excluded, never rewritten.
SAFETY_CATEGORIES = ("agriculture", "survival")
# word-start stems, so plurals and inflections ("campfires", "knives", "poisons", "treated") are caught too
RISKY_STEMS = ["fire", "campfire", "burn", "flame", "knif", "knive", "blade", "axe", "sword", "mushroom", "berr", "forag",
               "edible", "poison", "toxic", "untreated", "unsafe water", "wild food", "drink", "medic", "cure", "treat",
               "wound", "bleed", "bleach", "antidote", "pesticide", "herbicide", "cut"]
RISKY_RE = re.compile(r"\b(" + "|".join(re.escape(k) for k in RISKY_STEMS) + r")\w*")


def safety_exclude(records):
    """Split off risky records in safety categories (not rewritten). Others pass through."""
    keep, out = [], []
    for r in records:
        if r.get("category") in SAFETY_CATEGORIES:
            text = norm(" ".join(filter(None, [r["question"], str(r.get("answer") or ""), " ".join(r.get("options") or []),
                                               r.get("supportingPassage") or ""])))
            hits = sorted(set(m.group(1) for m in RISKY_RE.finditer(text)))
            if hits:
                out.append({"record": r, "reason": "risky topic (PR 95 D7): " + ", ".join(hits)})
                continue
        keep.append(r)
    return keep, out


def release_gates(records):
    """Open sign-offs that must close before a pack ships (PR 95 D1, D4, D7). Status is recorded by humans."""
    gates = [{"gate": "human_review_every_record", "status": "open", "why": "PR 95 D1: AI-written and machine-translated sources need review"},
             {"gate": "age_band_assigned_per_record", "status": "open", "why": "PR 95 D2: one band per record"}]
    if any(r["source"]["pack"] == "sharealike" for r in records):
        gates.append({"gate": "lawyer_review_share_alike", "status": "open", "why": "PR 95 D4: lawyer not yet named"})
    if any(r["category"] in SAFETY_CATEGORIES for r in records):
        gates.append({"gate": "named_safety_reviewer_signoff", "status": "open", "why": "PR 95 D7: reviewer not yet named"})
    if any(r["language"] == "mk" for r in records):
        gates.append({"gate": "native_macedonian_review", "status": "open", "why": "machine-translated yes/no pack"})
    return gates


C1 = re.compile("[\u0080-\u009f]")
PACK_FOR_STATUS = {"cleared": "open", "sharealike": "sharealike", "hold": "quarantine"}
ID_RE = re.compile(r"^(EN|MK)-[A-Z]{2,4}-[0-9]{6}$")


def validate_record(r, manifest, expected_pack=None, require_band=False):
    """Checks the rules in schema/record.schema.json plus licence gating against the manifest."""
    errs = []
    if not isinstance(r, dict):
        return ["record is not an object"]
    for k in ("id", "language", "contentType", "question", "category", "source", "adaptationHistory", "flags"):
        if r.get(k) in (None, ""):
            if not (k in ("adaptationHistory", "flags") and isinstance(r.get(k), list) and k in r):
                errs.append("missing " + k)
    if r.get("adaptationHistory") in ([], None):
        errs.append("missing adaptationHistory")
    if not isinstance(r.get("id"), str) or not ID_RE.match(r.get("id") or ""):
        errs.append("bad id format")
    if not (isinstance(r.get("flags"), list) and all(isinstance(x, str) for x in r["flags"])):
        errs.append("flags must be a list of strings")
    if r.get("verified") is not False:
        errs.append("verified must be false on import")
    if r.get("ageBand") not in AGE_BANDS:
        errs.append("ageBand must be null or one of 5-7, 8-10, 11-12")
    if require_band and r.get("ageBand") is None:
        errs.append("ageBand missing")
    if r.get("language") not in ("en", "mk"):
        errs.append("bad language")
    if r.get("contentType") not in ("explanatory", "multiple_choice", "boolean"):
        errs.append("bad contentType")
    opts = r.get("options")
    if opts is not None and not (isinstance(opts, list) and all(isinstance(x, str) for x in opts)):
        errs.append("options must be a list of strings")
        opts = []
    for k in ("question", "category"):
        if not isinstance(r.get(k), str):
            errs.append(k + " must be a string")
    if r.get("supportingPassage") is not None and not isinstance(r.get("supportingPassage"), str):
        errs.append("supportingPassage must be a string")
    q = r.get("question") if isinstance(r.get("question"), str) else ""
    text = " ".join([q, str(r.get("answer") or ""), " ".join(opts or []), str(r.get("supportingPassage") or "")])
    if any(m in text for m in MOJIBAKE) or C1.search(text):
        errs.append("broken characters")
    ct = r.get("contentType")
    if ct == "explanatory" and not (isinstance(r.get("answer"), str) and r["answer"].strip()):
        errs.append("empty answer")
    if ct == "multiple_choice":
        o, ci = opts or [], r.get("correctIndex")
        if len(o) < 2:
            errs.append("fewer than 2 options")
        if not isinstance(ci, int) or isinstance(ci, bool) or not (0 <= ci < len(o)):
            errs.append("correct index out of range")
        if len(set(o)) != len(o):
            errs.append("duplicate options")
        if isinstance(ci, int) and not isinstance(ci, bool) and 0 <= ci < len(o) and r.get("answer") != o[ci]:
            errs.append("answer differs from options[correctIndex]")
    if ct == "boolean":
        if not isinstance(r.get("answer"), bool):
            errs.append("boolean answer missing")
        if not (r.get("supportingPassage") or "").strip():
            errs.append("missing supporting passage")
    if r.get("language") == "mk" and ct != "boolean":
        errs.append("Macedonian content is yes/no only for now (PR 95 D3)")
    if r.get("language") == "mk" and q and not re.search("[\u0400-\u04FF]", q):
        errs.append("Macedonian record has no Cyrillic question")
    src = r.get("source") if isinstance(r.get("source"), dict) else {}
    m = manifest["sources"].get(src.get("dataset"))
    if not m:
        errs.append("source not in manifest")
    else:
        want = PACK_FOR_STATUS.get(m["status"])
        if want is None:
            errs.append("source status %s is not importable" % m["status"])
        elif src.get("pack") != want:
            errs.append("pack %r does not match manifest status %s (expected %s)" % (src.get("pack"), m["status"], want))
        if expected_pack is not None and want is not None and expected_pack != want:
            errs.append("record stored in %r but belongs in %r" % (expected_pack, want))
        if src.get("licence") != m.get("licence"):
            errs.append("licence differs from manifest")
        if r.get("language") != m.get("language"):
            errs.append("language differs from manifest")
    for k in ("originalId", "licence", "dataset"):
        if not src.get(k):
            errs.append("source." + k + " missing")
    return errs
