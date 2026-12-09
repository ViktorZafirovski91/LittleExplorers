#!/usr/bin/env python3
"""SessionStart: print compact project state (status head + git summary) so work can resume without re-reading everything. Read-only."""
import os, subprocess, sys
root = os.environ.get("CLAUDE_PROJECT_DIR", ".")
out = []
p = os.path.join(root, "docs", "06_PROJECT_TRACKING", "CURRENT_STATUS.md")
if os.path.isfile(p):
    out.append("## CURRENT_STATUS (head)")
    out += open(p, encoding="utf-8").read().splitlines()[:40]
def git(*a):
    try:
        return subprocess.run(["git", "-C", root, *a], capture_output=True, text=True, timeout=10).stdout.strip()
    except Exception:
        return ""
b, s = git("branch", "--show-current"), git("status", "--short")
out.append(f"## git: branch={b or '?'}; changed files={len(s.splitlines()) if s else 0}")
if s:
    out += s.splitlines()[:15]
print("\n".join(out))
