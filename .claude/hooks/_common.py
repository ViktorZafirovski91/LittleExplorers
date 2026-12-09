"""Shared helpers for hooks. Hooks read JSON on stdin; exit 2 = block/feedback (stderr shown to Claude)."""
import json, os, sys, datetime

def load():
    try:
        return json.load(sys.stdin)
    except Exception:
        return {}

def log(hook, msg):
    try:
        d = os.path.join(os.environ.get("CLAUDE_PROJECT_DIR", "."), ".claude", "logs")
        os.makedirs(d, exist_ok=True)
        with open(os.path.join(d, "hooks.log"), "a", encoding="utf-8") as f:
            f.write(f"{datetime.datetime.now().isoformat(timespec='seconds')} {hook} {msg}\n")
    except Exception:
        pass

def block(hook, reason):
    log(hook, "BLOCK " + reason)
    sys.stderr.write(f"[{hook}] {reason}\n")
    sys.exit(2)
