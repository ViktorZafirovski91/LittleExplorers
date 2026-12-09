---
name: agent-evaluation
description: Measure whether agents/skills actually improve outcomes versus a no-agent baseline. Use when adding or changing an agent, skill, hook or rule, and at each stage gate.
---
# agent-evaluation
**Purpose** Don't assume agents help — measure. **Use** before promoting a stage or keeping a new component. **Don't use** per routine task.
**Inputs** A change to evaluate; scenarios in `docs/AGENT_ECOSYSTEM/EVALUATION.md`.

**Procedure** 1 Pick 3+ representative scenarios (small bug, small feature, investigation). 2 Run each twice: baseline (single agent, no delegation) and ecosystem (orchestrated). 3 Record per run: quality (acceptance criteria met, defects found later), wall time, tokens/cost, agent invocations, repeated file reads, rework cycles, human interventions. 4 Compare; keep a component only if quality improves or cost drops without quality loss. 5 Log in `EVALUATION.md` with date and conclusion.
**Rules** Same task text for both runs; verify outcomes independently; report "not measured" instead of estimating.
**Validation** Table filled with real numbers; decision recorded (keep / change / remove).
**Related** task-package.
