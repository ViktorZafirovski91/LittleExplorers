---
name: repo-exploration
description: Token-efficient method to understand unfamiliar code or the repo before changing it. Use before planning, designing or implementing in an area not yet understood.
---
# repo-exploration
**Purpose** Learn conventions and affected code with minimal reading. **Don't use** when the task package already lists the exact files and conventions.
**Inputs** A concrete question ("where is X handled?", "which pattern do we use for Y?").

**Procedure**
1. Write the question. 2. `git status` and `git log -n 10 --oneline` for context. 3. List top-level structure only (`ls`, glob). 4. Read manifests (`*.csproj`, `pubspec.yaml`, `package.json`) for stack/versions. 5. Grep for symbols/keywords; open the smallest useful ranges. 6. Find one existing example of the pattern you need and follow it. 7. Check existing tests/CI config for how things are verified. 8. Summarise in ≤ 10 lines: facts, files, conventions, unknowns.
**Rules** Don't read whole large files; don't re-read what you've summarised; record findings in the report, not in permanent docs (unless it is a lasting convention → propose to Orchestrator). Say "not found" rather than guessing.
**Validation** Every claim cites a file/line; unknowns listed.
**Output** Short findings summary. **Related** task-package.
