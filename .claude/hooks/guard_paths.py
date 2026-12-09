#!/usr/bin/env python3
"""PreToolUse(Edit|Write): block writes to secrets, git internals and hook/permission config."""
import re, sys, os
sys.path.insert(0, os.path.dirname(__file__))
from _common import load, block

PROTECTED = [
    (r"(^|/)\.env(\.(?!example$|sample$)[^/]*)?$", "environment/secret file"),
    (r"\.(pem|key|p12|pfx|keystore|jks)$", "key/certificate file"),
    (r"(^|/)\.git/", "git internals"),
    (r"(^|/)\.claude/(settings\.json|hooks/)", "ecosystem safety config (change deliberately, by the user)"),
    (r"(^|/)(secrets?|credentials?)\.(json|ya?ml|txt)$", "credentials file"),
]
d = load()
path = ((d.get("tool_input") or {}).get("file_path") or "").replace("\\", "/")
for pat, why in PROTECTED:
    if re.search(pat, path):
        block("guard_paths", f"writing {path} is blocked ({why}). Ask the user.")
sys.exit(0)
