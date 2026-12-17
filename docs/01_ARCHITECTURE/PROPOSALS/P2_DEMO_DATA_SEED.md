# Proposal P2: demo data seed script (PROPOSAL, nothing implemented)
Status: **Proposed**, for Viktor's decision. Draft PR, docs only.
Why: a fresh database has no categories, questions or family, so the app and CMS show empty screens. Viktor needs a one-command way to get a testable demo, on a phone or on the web preview (P1).

## Design in one line
A script `scripts/seed_demo.py` (Python 3 standard library only, no new dependency) that drives the **public HTTP API** of a locally running backend, so it exercises the same validation, workflow and release code as real use. No backend code change, no direct SQL.

## What it creates (idempotent: re-running skips what exists)
1. **Staff:** signs in as the bootstrap Admin (`Identity__BootstrapAdmin__Email/Password`, passed as env vars, never stored in the repo). Optionally creates a second staff user with the Reviewer role via `POST /admin/staff`, so the independence rule (approver differs from last editor) is met honestly; without it, Admin self-approves as the preview did.
2. **Content:** 5 categories (e.g. space, animals, body, weather, how-things-work) with MK and EN names; about 20 questions (mix of free and premium, all three age bands), each with Macedonian source text (`method: original`), English translation (`method: machine_edited`), three level texts, objective, 1 source and a 2-3 item quiz (multiple choice and true/false). Each translation goes check, approve; then publish a release for `mk` and `en`.
3. **Demo family:** registers `demo@example.test` (test domain, fixed documented password for local use only), confirms the email by reading the code from the dev email outbox folder (`Identity__Email__OutboxPath`), sets a parent PIN, creates two profiles (one 5-7 learning MK, one 8-10 learning EN), and has the Admin grant the family a **Family** plan via `/billing/admin/families/{id}/grants` (source `manual`, reason "demo") so premium questions are viewable. A `--no-premium` flag skips the grant to test the lock.
4. Optional `--activity`: none by default; the app generates real events when used. No child names: profile names are neutral ("Demo A", "Demo B").

## Content source and approval
The question texts must be **written, accurate and child-appropriate**. Proposal: I draft the 20 questions in `scripts/seed_data/demo_content.json` (data file, reviewable diff), marked "demo content, not for release", never reused for the real library. A native MK reviewer check is **not** implied (same open label-review decision); the file says so.

## Safety
- Refuses to run unless the API URL host is `localhost`/`127.0.0.1` (override flag deliberately absent), so demo accounts and a fixed password never reach a shared server.
- Reads secrets only from env vars; prints no tokens or passwords; no real emails or names; nothing in analytics or logs.
- Releases are write-once and protected (publish with no change gives 409): the script skips publishing when nothing changed, and warns that demo releases cannot be deleted from a database, only the database reset (`docker compose down -v`).

## Alternatives considered
| Option | Verdict |
|---|---|
| EF Core seed in the API (hosted service, like the Admin bootstrapper) | More code in production binaries, bypasses workflow rules, risk of running in production. Rejected. |
| SQL dump | Breaks on every migration, bypasses checks. Rejected. |
| HTTP script (proposed) | Tests the real API too; fails loudly when contracts change. |

## Work package (if approved)
1. developer: script and data file; unit tests for the data validation and the idempotent flow against a stub server; **executed** end-to-end run on a local PostgreSQL + API (needs a .NET SDK in the session).
2. qa: fresh DB run, second run (idempotency), run with flag combinations. reviewer: diff review incl. the localhost-only guard.
3. Docs: `SCAFFOLD.md` run section, `CURRENT_STATUS.md`. Effort about 1 day.

## Questions for Viktor
1. OK for me to draft the 20 demo questions (MK + EN), as demo content only?
2. Second Reviewer user for honest approvals, or Admin self-approve? Recommended: second Reviewer.
3. Family plan grant by default so premium shows? Recommended: yes, with `--no-premium`.
