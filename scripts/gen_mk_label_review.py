#!/usr/bin/env python3
"""Regenerate docs/05_QUALITY/MK_LABEL_REVIEW/MK_LABEL_REVIEW_SHEET.csv from the mobile ARB files.
Read-only on the translations: it never edits an .arb file. Run from the repo root."""
import csv, json, re, pathlib, sys

root = pathlib.Path(__file__).resolve().parent.parent
l10n = root / "mobile/lib/l10n"
en = json.loads((l10n / "app_en.arb").read_text(encoding="utf-8"))
mk = json.loads((l10n / "app_mk.arb").read_text(encoding="utf-8"))
keys = [k for k in en if not k.startswith("@")]
missing = [k for k in keys if k not in mk]
if missing:
    sys.exit(f"keys without a Macedonian text: {missing}")

usage = {k: set() for k in keys}
for f in sorted((root / "mobile/lib").rglob("*.dart")):
    if f.parent == l10n:
        continue
    text = f.read_text(encoding="utf-8")
    rel = f.relative_to(root / "mobile/lib").as_posix()
    for k in keys:
        if re.search(r"\b(?:l10n|l|t|loc|strings|AppLocalizations\.of\(\w+\)!?)\.%s\b" % re.escape(k), text):
            usage[k].add(rel)

def area(path):
    m = re.match(r"features/(\w+)/(\w+)\.dart", path)
    return f"{m.group(1)}/{m.group(2)}" if m else path

def screens(k):
    return "; ".join(sorted(area(p) for p in usage[k])) or "(not found in code, check by hand)"

def placeholders(k):
    return ", ".join("{%s}" % p for p in dict.fromkeys(re.findall(r"\{(\w+)(?:,|\})", mk[k])))

rows = []
for k in keys:
    rows.append([f"mobile:{k}", en[k], mk[k], screens(k), placeholders(k), "", ""])
# CMS has no Macedonian UI of its own (English only). One built-in Macedonian default exists.
rows.append(["cms:trueFalse.true", "True", "Точно", "CMS question editor, Macedonian true/false quiz default (web/projects/cms/src/app/pages/translation-panel.component.ts)", "", "", ""])
rows.append(["cms:trueFalse.false", "False", "Неточно", "CMS question editor, Macedonian true/false quiz default (same file)", "", "", ""])

out = root / "docs/05_QUALITY/MK_LABEL_REVIEW/MK_LABEL_REVIEW_SHEET.csv"
if out.exists() and "--force" not in sys.argv:
    with out.open(encoding="utf-8-sig", newline="") as fh:
        if any(r[5].strip() or r[6].strip() for r in list(csv.reader(fh))[1:] if len(r) > 6):
            sys.exit("the existing sheet has verdicts or corrections; copy it elsewhere first, or pass --force")
with out.open("w", encoding="utf-8-sig", newline="") as fh:
    w = csv.writer(fh)
    w.writerow(["Key", "English text", "Macedonian text (current)", "Where it appears", "Keep unchanged in text", "Verdict (OK / Change / Unsure)", "Correction and comment"])
    w.writerows(rows)
print(f"{len(rows)} rows -> {out.relative_to(root)}; keys with no code usage found: {[k for k in keys if not usage[k]]}")
