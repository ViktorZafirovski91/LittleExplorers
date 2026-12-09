# Project Master Brief — WHY? (Little Explorers)
| ID | Version | Status | Owner | Updated |
|---|---|---|---|---|
| PMB-001 | 1.0 | Approved (founder, 2026-12-09); open questions in the feature briefs remain open | Founder | 2026-12-09 |

## Purpose and vision
Bilingual (Macedonian + English) educational discovery app for children 5–12: curiosity-driven questions with age-adapted explanations, illustrations and quizzes. Parents are the buyers/account owners; children are users. Not a textbook and not an open chatbot. Original brand/content; no implied tie to the "1000 зошто – 1000 затоа" publisher. Background: `../WHY_Concept_and_Implementation_Plan.html`.

## Scope (MVP, Draft)
Parent account + child profiles; MK/EN with language selection; 8 categories, 150–200 reviewed questions with 3 explanation levels (5–7, 8–10, 11–12); quizzes, favourites, basic progress; parent dashboard; admin CMS with review workflow; free + paid plans via entitlement service; basic offline. **Out of MVP:** AI chat, school accounts, complex animation, extra languages, ads.

## Users and key use cases
Child explores a question → reads/answers quiz → follows related questions. Parent registers, manages profiles/language/subscription, views progress. Editor authors, reviews and publishes content.

## Technology stack (decided by founder)
Flutter (mobile) · Angular (web portal, CMS) · ASP.NET Core LTS modular monolith (Identity/Family, Content, Learning, Billing/Entitlements, Media) · PostgreSQL + EF Core · SQLite offline · REST + OpenAPI · object storage/CDN. Decisions: ADR-0001.

## Non-functional requirements
Privacy-by-design for child data (data minimisation, parent consent, no behavioural ads); security per `docs/05_QUALITY/SECURITY_CHECKLIST` (Stage 2); first question readable < 2 s on mid-range Android (target); crash-free sessions ≥ 99.5% (target); accessibility basics.

## Constraints
Bootstrapped (~€2.4–4.1k initial, ~€300/month); solo founder-developer; free translation workflow with founder review (ADR-0002); North Macedonia first.

## Assumptions / open questions
- Payment provider for a North Macedonian entity: **open**.
- Parent portal on Angular vs Flutter Web (two-frontend cost): **open**.
- Third language (e.g. Albanian): **open**, validate in interviews.
- Legal entity, trademark clearance for "WHY?": **open**.

## Risks
Content errors; copyright/trademark; child-privacy compliance; low willingness to pay; solo-founder capacity. (Details in the plan, not duplicated here.)

## Status and links
Status: `../06_PROJECT_TRACKING/CURRENT_STATUS.md` · Features: `../02_FUNCTIONALITY/FEATURE_INDEX.md` · Architecture: `../01_ARCHITECTURE/SYSTEM_ARCHITECTURE.md`
