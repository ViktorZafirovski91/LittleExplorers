#!/usr/bin/env python3
"""Deterministic tests for the hooks. Usage: python3 scripts/test_hooks.py"""
import json, os, subprocess, sys, tempfile
root = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
env = dict(os.environ, CLAUDE_PROJECT_DIR=root)
def run(hook, payload):
    p = subprocess.run([sys.executable, os.path.join(root, ".claude/hooks", hook)], input=json.dumps(payload), capture_output=True, text=True, env=env)
    return p.returncode, p.stderr + p.stdout
tmp = tempfile.mkdtemp()
leak = os.path.join(tmp, "a.txt"); open(leak, "w").write('api_key = "' + "abcd1234" * 3 + '"\n')
clean = os.path.join(tmp, "b.txt"); open(clean, "w").write("hello world\n")
fake_token = "gh" + "p_" + "A" * 36
tok = os.path.join(tmp, "c.txt"); open(tok, "w").write("t=" + fake_token + "\n")
B = lambda c: {"tool_input": {"command": c}}
P = lambda f: {"tool_input": {"file_path": f}}
cases = [
 ("guard_bash.py", B("git status"), 0), ("guard_bash.py", B("git push --force origin main"), 2),
 ("guard_bash.py", B("git push --force-with-lease origin x"), 0), ("guard_bash.py", B("git reset --hard HEAD~1"), 2),
 ("guard_bash.py", B("rm -rf /"), 2), ("guard_bash.py", B("rm -rf ./build"), 0),
 ("guard_bash.py", B("psql -c 'DROP TABLE users'"), 2), ("guard_bash.py", B("git commit --no-verify -m x"), 2),
 ("guard_bash.py", {}, 0),
 ("guard_paths.py", P("/x/.env"), 2), ("guard_paths.py", P("/x/.env.example"), 0), ("guard_paths.py", P("/x/src/a.cs"), 0),
 ("guard_paths.py", P("/x/.claude/hooks/guard_bash.py"), 2), ("guard_paths.py", P("/x/server.pem"), 2),
 ("scan_secrets.py", P(leak), 2), ("scan_secrets.py", P(tok), 2), ("scan_secrets.py", P(clean), 0),
 ("scan_secrets.py", P("/nonexistent"), 0), ("session_context.py", {}, 0),
]
bad = 0
for h, pl, want in cases:
    rc, out = run(h, pl)
    ok = rc == want and ("abcd1234abcd" not in out) and (fake_token not in out)
    bad += not ok
    print(("PASS" if ok else "FAIL"), h, json.dumps(pl)[:70], f"rc={rc} want={want}")
print("RESULT:", "FAIL" if bad else "PASS", f"({len(cases)-bad}/{len(cases)})")
sys.exit(1 if bad else 0)
