#!/usr/bin/env python3
"""Static validation of the agent ecosystem. Exit 1 on any error. Usage: python3 scripts/validate_ecosystem.py"""
import json, os, re, sys, glob
root = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
errs, warns = [], []
def rd(p): return open(os.path.join(root, p), encoding="utf-8").read()
def exists(p): return os.path.exists(os.path.join(root, p))
def front(text):
    m = re.match(r"---\n(.*?)\n---\n", text, re.S)
    if not m: return None
    return dict(l.split(":", 1) for l in m.group(1).splitlines() if ":" in l and not l.startswith(" "))

KNOWN_TOOLS = {"Read","Grep","Glob","Write","Edit","Bash","WebFetch","WebSearch"}
READ_ONLY = {"reviewer","security-reviewer","explorer"}
agents = sorted(glob.glob(os.path.join(root, ".claude/agents/*.md")))
skills = sorted(glob.glob(os.path.join(root, ".claude/skills/*/SKILL.md")))
skill_names = set()
if not exists("CLAUDE.md"): errs.append("CLAUDE.md missing")

for a in agents:
    n = os.path.basename(a)[:-3]; t = open(a, encoding="utf-8").read(); f = front(t)
    if not f: errs.append(f"{n}: no frontmatter"); continue
    for k in ("name","description","tools"):
        if k not in f: errs.append(f"{n}: frontmatter missing {k}")
    if f.get("name","").strip() != n: errs.append(f"{n}: name != filename")
    tools = {x.strip() for x in f.get("tools","").split(",") if x.strip()}
    if tools - KNOWN_TOOLS: errs.append(f"{n}: unknown tools {tools-KNOWN_TOOLS}")
    for sec in ("ROLE","RESPONSIBILITIES","SCOPE","OUT OF SCOPE","INPUT","OUTPUT","PROCEDURE","ESCALATE","DONE WHEN"):
        if sec not in t: errs.append(f"{n}: missing section {sec}")
    if n in READ_ONLY and tools & {"Edit","Write"}: errs.append(f"{n} must be read-only (no Edit/Write)")
    for sk in (x.strip() for x in f.get("skills","").split(",") if x.strip()):
        if not exists(f".claude/skills/{sk}/SKILL.md"): errs.append(f"{n}: frontmatter skills names missing skill '{sk}'")
    if n == "developer" and "qa" not in rd("CLAUDE.md"): errs.append("independent verification rule missing")

for s in skills:
    n = os.path.basename(os.path.dirname(s)); f = front(open(s, encoding="utf-8").read())
    skill_names.add(n)
    if not f or f.get("name","").strip() != n or "description" not in f: errs.append(f"skill {n}: bad frontmatter")

# references: backticked paths and skill names must exist
corpus = [("CLAUDE.md", rd("CLAUDE.md"))] + [(os.path.relpath(p, root), open(p, encoding="utf-8").read()) for p in agents + skills]
for name, text in corpus:
    for ref in re.findall(r"`(\.claude/skills/[^`/]+)/SKILL\.md`", text):
        if not exists(ref + "/SKILL.md"): errs.append(f"{name}: missing skill file {ref}")
    for ref in re.findall(r"`((?:docs)/[^`\s<>*]+\.(?:md|html))`", text):
        if not exists(ref): errs.append(f"{name}: missing doc {ref}")

# settings + hooks
try:
    st = json.loads(rd(".claude/settings.json"))
    for ev, groups in st.get("hooks", {}).items():
        for g in groups:
            for h in g["hooks"]:
                m = re.search(r"\.claude/hooks/[\w\-]+\.py", h["command"])
                if not m or not exists(m.group(0)): errs.append(f"hook {ev}: script not found in '{h['command']}'")
except Exception as e:
    errs.append(f"settings.json invalid: {e}")

# markdown relative links under docs
for md in glob.glob(os.path.join(root, "docs/**/*.md"), recursive=True):
    for link in re.findall(r"\]\(([^)#\s]+)\)", open(md, encoding="utf-8").read()):
        if "://" in link or link.startswith("mailto:"): continue
        if not os.path.exists(os.path.normpath(os.path.join(os.path.dirname(md), link))):
            errs.append(f"{os.path.relpath(md, root)}: broken link {link}")

# every requirement ID in a feature brief has a traceability row
for md in glob.glob(os.path.join(root, "docs/02_FUNCTIONALITY/F*/FEATURE_MASTER_BRIEF.md")):
    t = open(md, encoding="utf-8").read()
    reqs = set(re.findall(r"^- \*\*(F\d+-R\d+)\*\*", t, re.M))
    rows = set(re.findall(r"^\| (F\d+-R\d+) \|", t, re.M))
    for r in sorted(reqs - rows): errs.append(f"{os.path.relpath(md, root)}: {r} has no traceability row")
    for r in sorted(rows - reqs): errs.append(f"{os.path.relpath(md, root)}: traceability row {r} has no requirement")

# always-loaded context estimate (chars/4)
always = len(rd("CLAUDE.md"))
for r in glob.glob(os.path.join(root, ".claude/rules/*.md")):
    t = open(r, encoding="utf-8").read()
    if "paths:" not in t: always += len(t)
hook_scripts = set()
if "st" not in globals(): errs.append("hook count unavailable: settings.json did not load")
else:
    hook_scripts = {m.group(0) for g in st.get("hooks", {}).values() for x in g for h in x["hooks"] for m in [re.search(r"\.claude/hooks/[\w\-]+\.py", h["command"])] if m}
print(f"agents={len(agents)} skills={len(skills)} hook_scripts={len(hook_scripts)} | always-loaded context ≈ {always//4} tokens (CLAUDE.md + unscoped rules)")
if always // 4 > 2500: warns.append("always-loaded context > 2500 tokens; trim CLAUDE.md")
for w in warns: print("WARN:", w)
for e in errs: print("ERROR:", e)
print("RESULT:", "FAIL" if errs else "PASS")
sys.exit(1 if errs else 0)
