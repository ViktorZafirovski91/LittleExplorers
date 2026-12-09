#!/usr/bin/env python3
"""PreToolUse(Bash): block destructive commands. Failure mode: blocks with reason; anything else passes."""
import re, sys, os
sys.path.insert(0, os.path.dirname(__file__))
from _common import load, block

RULES = [
    (r"\bgit\s+push\b.*(\s--force(?!-with-lease)\b|\s-f\b)", "force push is not allowed"),
    (r"\bgit\s+reset\s+--hard\b", "git reset --hard discards work"),
    (r"\bgit\s+clean\b.*-[a-z]*f", "git clean -f deletes untracked files"),
    (r"\bgit\s+(checkout|restore)\s+(--\s+)?\.\s*$", "would discard all working-tree changes"),
    (r"\bgit\s+branch\s+-D\b", "forced branch deletion"),
    (r"--no-verify\b", "do not bypass git hooks"),
    (r"\brm\s+-[a-zA-Z]*[rR][a-zA-Z]*f?[a-zA-Z]*\s+(/|~|\$HOME|\*|\.\s*$|\.\.)", "recursive delete of a broad path"),
    (r"\b(drop|truncate)\s+(database|table|schema)\b", "destructive SQL needs explicit user approval"),
    (r"\bcurl\b[^|]*\|\s*(sudo\s+)?(ba)?sh\b", "piping downloads into a shell"),
]

d = load()
cmd = (d.get("tool_input") or {}).get("command", "")
for pat, why in RULES:
    if re.search(pat, cmd, re.I):
        block("guard_bash", f"{why}. Ask the user for explicit approval instead. Command: {cmd[:120]}")
sys.exit(0)
