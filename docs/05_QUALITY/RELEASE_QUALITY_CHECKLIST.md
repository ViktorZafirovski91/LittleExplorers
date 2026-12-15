# Release and quality checklist
Two levels: **A. Slice done** (maps to `../03_ENGINEERING_STANDARDS/QUALITY_GATES.md` gates 3-7, run for every PR) and **B. Beta / public release** (not yet applicable: hosting, store accounts, CI/CD and legal inputs do not exist).

## A. Slice done (every PR)
**Scope and code**
- [ ] Only Approved requirements implemented; diff matches the task package; no unrelated changes.
- [ ] `CODE_STANDARDS.md` followed; `CODE_MAP.md` updated for new public types; `scripts/check_duplication.sh` run.
- [ ] Traceability table in the feature brief updated (requirement -> code -> tests).

**Tests (report in four buckets: executed-passed / failed / not executed / N/A)**
- [ ] Positive, negative, boundary, failure and regression cases for the changed behaviour; authorisation negatives for new endpoints.
- [ ] Backend: `dotnet test`; CMS: `ng test` + build; Mobile: `flutter analyze` + `flutter test`. Where an SDK is missing in the session, say "not executed locally, CI is the verification" and wait for green CI.
- [ ] Database changes: migration applied on PostgreSQL (CI `migrations-postgres` job) and model-vs-migration check green; SQLite-only coverage is stated as such.
- [ ] No test skipped, disabled or loosened to get green.

**Review and CI**
- [ ] `reviewer` reviewed the **current head commit**; no open Critical/High; Medium/Low recorded in the PR.
- [ ] All required CI checks green on that commit (none pending, failed or missing).
- [ ] Security checklist and child privacy checklist sections applied where the change touches them.

**Docs and status**
- [ ] Brief, ADR slice notes and `CURRENT_STATUS.md` updated (done / active / next / open decisions); tracker artifact refreshed.
- [ ] Limitations and "not verified" items listed honestly (e.g. no device run, MK labels need native check).
- [ ] Change does not settle a decision that is Viktor's; if unsure, leave the PR for his say-so.

## B. Beta / public release (preconditions, all currently open)
**Quality targets from the Master Brief (measure, do not assume)**
- [ ] First question readable < 2 s on a mid-range Android (target); measured on a real device, device model recorded.
- [ ] Crash-free sessions >= 99.5% (target) with a crash reporting approach that passes the child privacy checklist.
- [ ] Accessibility basics: TalkBack/VoiceOver pass over main flows, text scaling, contrast, touch target size; not yet done (no device run).
- [ ] Registration/login p95 < 1 s (F01 target) measured against a hosted backend.

**Content and language**
- [ ] Every published question is `approved` by a reviewer other than the author; the release is signed and checksum verified.
- [ ] Macedonian UI labels and content reviewed by a native speaker; fallback labels visible.
- [ ] Cyrillic/Latin rendering verified on target devices **[open decision: font]**.

**Operations (none exist yet)**
- [ ] Hosting, managed PostgreSQL with backups and a tested restore, secret store, TLS, forwarded-headers config **[open decision]**.
- [ ] Production config check: `Content:Signing:Required=true`, real email sender registered, Billing connection present, rate-limit and retention settings reviewed.
- [ ] Migration run plan and rollback for each release; migrations are not applied at startup.
- [ ] Monitoring and alerting for errors, purge jobs (account purge, report notes, event retention) and release publishing.
- [ ] CI/CD deployment pipeline and store accounts **[open decision]**.

**Legal and business (outside advice)**
- [ ] Consent method per market, privacy policy with retention periods, trademark, entity **[open decision]**.
- [ ] Payments **[deferred by Viktor 2026-12-15]**: no store listing with purchases until decided.

**Go/no-go**
- [ ] Security and child privacy checklists fully evaluated for the whole product, no open Critical/High, all N/A items justified, Viktor's explicit go.
