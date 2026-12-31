"""Command line: list, run, validate."""
import argparse
import glob
import json
import os
import re
import sys

from . import converters as C
from .common import load_manifest, read_text, write_json
from .quality import SAFETY_CATEGORIES, dedupe, release_gates, safety_exclude, screen, validate_record


def cmd_list(a):
    m = load_manifest()
    for sid, s in m["sources"].items():
        print("%-18s %-11s %-18s files: %s" % (sid, s["status"], s.get("licence"), ", ".join(s.get("files", [])) or "-"))
    return 0


def find(raw, sid, name):
    for p in (os.path.join(raw, sid, name), os.path.join(raw, name)):
        if os.path.exists(p):
            return p
    return None


def write_licence_file(path, pack, sources):
    """PR 95 D4: each pack ships its own licence file with per-pack credits (technical notice, not legal advice)."""
    lines = ["Little Explorers content pack: %s" % pack, ""]
    if pack == "sharealike":
        lines += ["This pack is licensed under share-alike terms (CC BY-SA 3.0 / 4.0, see credits). Keep it separate from the open pack.",
                  "Adaptations of these records must be shared under the same licence. Lawyer review is required before first release.", ""]
    lines.append("Credits:")
    for s in sources:
        lines.append("- %s | %s | %s | %s" % (s["name"], s["licence"], s.get("licenceUrl") or "-", s.get("attribution") or "-"))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


def cmd_run(a):
    m = load_manifest()
    raw, out = a.raw, a.out
    recs = []
    p = find(raw, "jigyasa-simple", "jigyasa_simple.jsonl")
    if p:
        recs += C.convert_jigyasa(p, m)
    d = os.path.join(raw, "opentriviaqa")
    if os.path.isdir(d):
        recs += C.convert_opentriviaqa(d, m, tuple(a.trivia_categories.split(",")))
    p = find(raw, "boolq-mk", "boolq_test_mk.jsonl")
    if p:
        recs += C.convert_boolq_mk(p, m)
    p = find(raw, "openbookqa-mk", "openbookqa_test_mk.jsonl")
    if p:
        recs += C.convert_openbookqa_mk(p, m)
    if not recs:
        print("no input files found under", raw)
        return 1
    screen(recs)
    quarantine = [r for r in recs if r["source"]["pack"] == "quarantine"]
    ok_in = [r for r in recs if r["source"]["pack"] != "quarantine"]
    # open pack first so a cleared record is never dropped in favour of a share-alike one
    ok_in.sort(key=lambda r: r["source"]["pack"] != "open")
    ok_in, unsafe = safety_exclude(ok_in)
    kept, rejected = dedupe(ok_in)
    final, invalid = [], []
    for r in kept:
        e = validate_record(r, m)
        (invalid if e else final).append({"record": r, "errors": e} if e else r)
    groups = {}
    for r in final:
        groups.setdefault((r["source"]["pack"], r["language"], r["contentType"]), []).append(r)
    for (pack, lang, ct), rs in groups.items():
        write_json(os.path.join(out, pack, "questions-%s-%s.json" % (lang, ct)), rs)
    for pack in set(k[0] for k in groups):
        ds = sorted(set(r["source"]["dataset"] for (pk, _, _), rs in groups.items() if pk == pack for r in rs))
        write_json(os.path.join(out, pack, "attribution.json"),
                   [{"dataset": d, "name": m["sources"][d]["name"], "licence": m["sources"][d]["licence"],
                     "licenceUrl": m["sources"][d].get("licenceUrl"), "url": m["sources"][d].get("url"),
                     "attribution": m["sources"][d].get("attribution")} for d in ds])
    for pack in set(k[0] for k in groups):
        ds = sorted(set(r["source"]["dataset"] for (pk, _, _), rs in groups.items() if pk == pack for r in rs))
        write_licence_file(os.path.join(out, pack, "LICENCE.txt"), pack, [m["sources"][d] for d in ds])
    for pack in set(k[0] for k in groups):
        write_json(os.path.join(out, pack, "release-gates.json"), release_gates([r for (pk, _, _), rs in groups.items() if pk == pack for r in rs]))
    write_json(os.path.join(out, "rejected", "unsafe.json"), unsafe)
    write_json(os.path.join(out, "rejected", "duplicates.json"), rejected)
    write_json(os.path.join(out, "rejected", "invalid.json"), invalid)
    write_json(os.path.join(out, "quarantine", "hold-sources.json"), quarantine)
    print("input %d | output %d | duplicates %d | invalid %d | unsafe %d | quarantined %d" %
          (len(recs), len(final), len(rejected), len(invalid), len(unsafe), len(quarantine)))
    for (pack, lang, ct), rs in sorted(groups.items()):
        print("  %-10s %s %-16s %d (flagged %d)" % (pack, lang, ct, len(rs), sum(1 for r in rs if any(f.startswith("sensitive") for f in r["flags"]))))
    return 0


def cmd_validate(a):
    m = load_manifest()
    bad, seen, seen_recs = 0, {}, []
    for p in sorted(glob.glob(os.path.join(a.out, "*", "questions-*.json"))):
        pack = os.path.basename(os.path.dirname(p))
        if pack in ("rejected", "quarantine"):
            continue
        try:
            data = json.loads(read_text(p))
        except ValueError as e:
            bad += 1
            print(p, "invalid JSON:", e)
            continue
        if not isinstance(data, list):
            bad += 1
            print(p, "top level must be a list")
            continue
        seen_recs.append((pack, (re.match(r'questions-(en|mk)-', os.path.basename(p)) or [None, '?'])[1], data))
        mt = re.match(r"questions-(en|mk)-(explanatory|multiple_choice|boolean)\.json$", os.path.basename(p))
        for r in data:
            rid = r.get("id") if isinstance(r, dict) else None
            e = validate_record(r, m, expected_pack=pack)
            if mt and isinstance(r, dict) and (r.get("language"), r.get("contentType")) != mt.groups():
                e.append("record language/contentType does not match file name")
            if rid in seen:
                e.append("duplicate id also in " + seen[rid])
            elif rid:
                seen[rid] = p
            if e:
                bad += 1
                print(p, rid, e)
    for pk, lang in sorted(set((pk, lg) for pk, lg, _ in seen_recs)):
        cats = set(r.get("category") for pk2, lg2, rs in seen_recs if (pk2, lg2) == (pk, lang) for r in rs if isinstance(r, dict))
        have = [c for c in SAFETY_CATEGORIES if c in cats]
        if have and len(have) != len(SAFETY_CATEGORIES):
            bad += 1
            print("agriculture and survival must launch together in %s/%s; only found: %s" % (pk, lang, ", ".join(have)))
    print("validation:", "FAILED %d" % bad if bad else "ok")
    return 1 if bad else 0


def main(argv=None):
    ap = argparse.ArgumentParser(prog="content_import")
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("list").set_defaults(fn=cmd_list)
    r = sub.add_parser("run")
    r.add_argument("--raw", default="datasets/raw")
    r.add_argument("--out", default="output")
    r.add_argument("--trivia-categories", default=",".join(C.DEFAULT_TRIVIA))
    r.set_defaults(fn=cmd_run)
    v = sub.add_parser("validate")
    v.add_argument("--out", default="output")
    v.set_defaults(fn=cmd_validate)
    a = ap.parse_args(argv)
    return a.fn(a)


if __name__ == "__main__":
    sys.exit(main())
