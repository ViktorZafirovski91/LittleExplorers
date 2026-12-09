#!/usr/bin/env python3
"""PostToolUse(Edit|Write): scan the written file for likely secrets; exit 2 feeds the finding back to Claude. Never prints the secret value."""
import re, sys, os
sys.path.insert(0, os.path.dirname(__file__))
from _common import load, block

PATTERNS = {
    "private key block": r"-----BEGIN [A-Z ]*PRIVATE KEY-----",
    "AWS access key id": r"\bAKIA[0-9A-Z]{16}\b",
    "GitHub token": r"\bgh[pousr]_[A-Za-z0-9]{30,}\b",
    "API key (sk-...)": r"\bsk-[A-Za-z0-9_\-]{24,}\b",
    "Slack token": r"\bxox[abprs]-[A-Za-z0-9-]{10,}\b",
    "hard-coded credential": r"(?i)\b(password|passwd|secret|api[_-]?key|token)\b\s*[:=]\s*[\"'][^\"'\s]{8,}[\"']",
}
d = load()
path = (d.get("tool_input") or {}).get("file_path") or ""
if not path or not os.path.isfile(path) or os.path.getsize(path) > 1_000_000:
    sys.exit(0)
try:
    text = open(path, encoding="utf-8", errors="ignore").read()
except Exception:
    sys.exit(0)
hits = []
for i, line in enumerate(text.splitlines(), 1):
    if "example" in line.lower() or "placeholder" in line.lower():
        continue
    for name, pat in PATTERNS.items():
        if re.search(pat, line):
            hits.append(f"line {i}: {name}")
if hits:
    block("scan_secrets", f"possible secret(s) in {path}: " + "; ".join(hits[:5]) + ". Remove it, use configuration/secret storage, and do not repeat the value.")
sys.exit(0)
