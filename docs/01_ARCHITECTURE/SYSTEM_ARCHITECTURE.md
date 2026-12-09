# System Architecture (Draft)
Status: Draft · derived from ADR-0001 and the plan §6/§7. Update via architect; decisions only as ADRs.

**Clients:** Flutter app (SQLite offline cache + queued progress) · Angular web (parent portal, public SEO pages) · Angular CMS.
**Backend (ASP.NET Core modular monolith):** Identity/Family · Content (questions, translations, review workflow) · Learning (quizzes, progress, favourites) · Billing/Entitlements (web, Apple, Google, promo, manual; server-side verification, idempotent webhooks) · Media (assets + rights register).
**Data:** PostgreSQL (EF Core). Key entities: family_account, child_profile, category(+translation), question, question_translation (3 explanation levels, review_status), quiz, media_asset, progress_event, favorite, entitlement.
**Principles:** language-neutral `question` + per-locale `question_translation`; locale resolution: learning language → app language → device → English; entitlements via one service (never provider status directly); analytics pseudonymous, no free text or child names.
**Open:** see Master Brief open questions.
