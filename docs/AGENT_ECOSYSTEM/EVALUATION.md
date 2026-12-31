# Agent Evaluation
Goal: show the ecosystem beats a single-agent baseline on quality, time, tokens and rework — or change it.

## Method
For each scenario run **A: baseline** (one agent, no delegation) and **B: ecosystem** (orchestrated). Same task text, clean branch each time. Verify outcomes independently of the agents.

## Scenarios (run once real code exists)
| # | Scenario | Why |
|---|---|---|
| S1 | Small bug fix with a failing test | Is the pipeline too heavy for small work? |
| S2 | Small feature (e.g. one endpoint + tests) | Core dev → qa → review loop |
| S3 | Investigation ("where/how is X done?") | Token efficiency of exploration |
| S4 | Medium feature needing a design choice | Planner/architect value |
| S5 | Interrupted-task recovery | Recovery from status + git state |

## Metrics per run
Acceptance criteria met (n/N) · defects found after "done" · wall time · tokens/cost · agent invocations · repeated file reads · rework cycles · user interventions · gate skipped?

## Results log
| Date | Scenario | Run | Criteria | Defects later | Time | Tokens | Invocations | Rework | Notes |
|---|---|---|---|---|---|---|---|---|---|
| — | — | — | not measured | — | — | — | — | — | No baseline exists yet: repository has no application code. |
| 2026-12-31 | Adoption of APS-review changes (keep-it-simple rule, size table, shared/high-risk gate, `explorer`, `security-reviewer`, `finish-task`, `orchestration`) | — | **not measured** | — | — | — | — | — | Changes made, effect on quality/tokens/rework not yet measured. To be evaluated with the `agent-evaluation` skill (scenarios S1-S4, baseline vs ecosystem). |

## Decision rule
Keep a component only if quality is higher, or cost is lower with equal quality. Record keep/change/remove here with the date.
