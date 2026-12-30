# ADR-0014: F01 parent web portal built with Flutter web
Status: **Proposed** (stack decided by the founder; the options below are proposals) · Date: 2026-12-30 · Deciders: Founder (Viktor)

## Context
- **Decided (founder, 2026-12-30):** the parent web portal (F01 web UI) is built with **Flutter web**, not Angular. This resolves the question [ADR-0001](ADR-0001-stack-and-modular-monolith.md) reserved (its option 2). Angular stays for the CMS (`web/projects/cms`). Not re-opened here.
- Facts (read, not run): `mobile/` already builds for web (`mobile/web/index.html`, `flutter build web` in `mobile.yml`, local preview via `scripts/serve_web_preview.mjs`, SCAFFOLD.md). `mobile/lib/core/` holds `api_client.dart`, `token_store.dart` (`SecureTokenStore` = flutter_secure_storage), `storage_factory_web.dart` (memory only, "local test target"); `features/accounts/` has auth, profile, settings, export and parent-gate screens plus `session_controller.dart`; l10n via ARB (`l10n.yaml`).
- API (Identity module): `/auth/register, confirm-email, login, refresh, forgot-password, reset-password, logout, me`; profiles CRUD; family `PUT /pin`, `POST /pin/verify`, `GET /export`, `POST /delete`, `POST /delete/cancel`. Tokens are returned in the JSON body (bearer + stateless 30-day refresh ticket; [ADR-0003](ADR-0003-f01-identity-and-family-model.md), [ADR-0010](ADR-0010-refresh-token-rotation.md) proposes rotation). There is **no CORS and no cookie auth**. Confirm-email takes an account id + code in the body; the brief lists "paste ID and code" as a known gap.
- Brief: web portal UI not built; acceptance 1 says register-to-profile in <3 min on mobile **and web**. SEO/public pages are not required by F01. Hosting is deferred ([ADR-0013](ADR-0013-hosting-cheap-eu-host-managed-postgres.md): API at `api.<domain>`, no domain yet).
- Angular `portal` today: placeholder shell only (CODE_MAP "Web"), SSR scaffold (`server.ts`, `main.server.ts`, `serve:ssr:portal`).

## Questions and options
**Q1 Project layout.** (a) **Same Flutter project (`mobile/`)**: web target already exists; add responsive layouts and a web entry/route set; zero duplication of api_client, accounts, ARB. Con: web bundle carries child-learning code, mobile-only plugins must stay web-safe. (b) Separate `web_portal` package plus extracted `packages/core`: clean bundle, but a refactor of working mobile code and a second app to maintain for a solo dev. (c) Copy code: rejected. **Recommend (a)** now, with an `AppShell` split (parent portal routes vs child mode, selected by `kIsWeb`); extract `packages/core` only if the web bundle or divergence hurts (trigger below).

**Q2 Angular `portal`.** (a) Remove; (b) keep for a future marketing/SEO site; (c) leave unused. **Recommend (a)**: nothing public/SEO is needed by F01 and a dead scaffold rots; a landing site can be a static page later. Clean: `web/angular.json` (portal project and `serve:ssr:portal` build config), `web/package.json` (`serve:ssr:portal`, now-unused `@angular/ssr`, `express`, `platform-server`, if CMS does not need them), `web/src/`, `server.ts`, `tsconfig.app.json`, `web.yml` (portal build/test steps), SCAFFOLD.md ("not yet decided" line, portal command), CODE_MAP "Web" row, ADR-0001 note, F01 brief gaps, `docs/` mentions of portal tests.

**Q3 Tokens, CORS, hosting.** Facts: on web flutter_secure_storage uses WebCrypto-encrypted `localStorage`, readable by any script on the origin, so XSS = token theft. Options: (a) **in-memory access token + refresh token in `sessionStorage`** (as the CMS `SessionService` does today), strict CSP, no third-party scripts; (b) in-memory only (reload signs out); (c) httpOnly cookie (needs **backend change**: cookie issue/refresh, CSRF defence, CORS credentials; separate decision/ADR, also raised in ADR-0010 Q5). **Recommend (a)**: a `SessionStorage` web `TokenStore` (not flutter_secure_storage), tokens never in URLs; adopt ADR-0010 rotation before web launch (a stolen web refresh token is otherwise valid 30 days); the sensitive parent PIN stays server-verified. Headers on the portal host: CSP (`default-src 'self'`; Flutter needs `'wasm-unsafe-eval'`, bundle CanvasKit with `--no-web-resources-cdn` as CI does, no CDN fonts), `frame-ancestors 'none'`, `X-Content-Type-Options`, `Referrer-Policy: no-referrer`, HSTS. **Same-origin** (portal host reverse-proxies `/api` to the API, like the preview script and CMS dev proxy) avoids adding CORS; separate origins need a CORS allow-list limited to the portal origin (ADR-0013 item 3). Recommend same-origin, decided with hosting.

**Q4 First slice (F01 R1-R7 on web).** In: register; confirm-email landing route (`/confirm-email?id=&code=`, auto-POST, replaces paste); sign-in/out; forgot and reset password (routes exist; reset landing `/reset-password?...`); profiles list/create/edit/delete; parent PIN set/verify; data export with browser file download (Blob); delete account with 30-day grace and cancel; consent shown at registration (R7). Out: child learning screens on web, payments (F06), CMS, account-status endpoint (still a gap; separate backend task), offline/persistence. A backend task may be needed only if the email link must point at the web origin (link template; see founder questions).

**Q5 Testing / CI (list only).** `flutter test` incl. widget tests at phone/tablet/desktop sizes (`tester.view.physicalSize`); extend `mobile.yml` to run web-portal tests and `flutter build web` (exists) with the portal entry; a Playwright smoke (register, confirm via fake email sender, sign in, add profile, export, sign out) against `flutter build web` served behind the same-origin proxy and a real API with a throwaway PostgreSQL (new `web-e2e` job, path-filtered to `mobile/**`, `backend/**`). Remove portal steps from `web.yml`. Never report unexecuted runs.

**Q6 Accessibility, size, browsers, language.** Flutter web paints to a canvas; the semantics tree is off until activated, so enable it from the start (`SemanticsBinding.instance.ensureSemantics()`) and test with Tab/Enter/Escape, visible focus, labelled fields and live-region errors; form `autofillHints` for password managers. Expect a multi-MB first load (CanvasKit ~1.5 MB+ plus app); measure and set a budget in CI, use deferred imports for child-mode code, serve compressed with long-cache hashed assets, loading splash in `index.html`. Browsers: current evergreen Chrome/Edge/Firefox/Safari; no IE/legacy. MK/EN through the existing ARB files (Nunito Cyrillic subset is bundled); language default from the browser locale. No SEO, so no SSR needed.

## Decision (proposed)
Flutter web inside `mobile/` (Q1a); remove the Angular `portal` (Q2a); sessionStorage tokens + CSP + same-origin, ADR-0010 rotation first (Q3a); slice per Q4; tests per Q5; semantics and size budget per Q6. No backend change except possibly the email-link template.

## Consequences
+ One UI stack and one codebase for parent flows; deletes dead Angular scaffold; reuses tested accounts code. − Heavier first load than Angular; weaker accessibility/keyboard defaults than DOM UI (extra testing); child-mode code ships to web unless deferred; web tokens exposed to XSS. **Would change this:** bundle over budget or a11y gaps that cannot be fixed → extract `packages/core` and separate app; SEO needed → static marketing site; XSS risk judged too high → cookie auth ADR.

## Founder questions (not decided here)
1. Domain/subdomain (`app.<domain>` or `portal.<domain>`) and where the web build is hosted (static host or behind the API host); same-origin proxy or CORS?
2. Should the email confirm and reset links open the web portal, the app (deep link), or the web page with an "open in app" option? Recommend web page first (works everywhere), app links later.
3. Is the portal also the place for parent purchases/subscription (F06) later?
4. Approve removing the Angular `portal` project?
5. Do ADR-0010 rotation before web launch? (recommended)

## Founder decisions (2026-12-30)
1. Stack: the parent web portal is Flutter web (decided before this ADR was drafted); Angular stays for the CMS only.
2. The unused Angular `portal` project is removed, as a separate cleanup PR after the Flutter web portal exists.
3. Email-confirmation and password-reset links open the web portal first (needs a link-template change in the backend email; app deep links later).
4. ADR-0010 refresh-token rotation is done before the web launch (a launch prerequisite, not a prerequisite to building the screens).
Still open: domain/subdomain and hosting of the web build (same-origin proxy preferred over CORS), and whether the portal later hosts F06 purchases.

## Implementation notes (2026-12-30, built by the developer, not independently verified)
- **Layout (Q1a):** same project, `kIsWeb && PORTAL` (default true) selects the portal (`isPortal` in `main.dart`); `--dart-define=PORTAL=false` keeps the old learning preview (P1). Child mode is not reachable on the portal (profile tile opens the editor; no dashboard). Deferred imports for child code were **not** done (bundle still carries it).
- **Routing:** Flutter's default **hash strategy**, no server rewrite rules. Links: `/#/confirm-email?userId=&token=`, `/#/reset-password?email=&token=` (hash, so the token is not sent to servers or in `Referer`). `onGenerateInitialRoutes` maps them to landing screens; everything else opens the normal home. Manual codes remain on the mobile app path.
- **Tokens (Q3a):** `WebTokenStore`: access token in memory, refresh token in sessionStorage (`le_refresh`), after a reload the access token is empty so the first call gets a 401 and `ApiClient` refreshes (seen live as one 401 per reload). Language choice in localStorage. No new package: storage and download use `dart:js_interop`. The first-launch language picker is skipped on the portal (browser language default, switch on the sign-in screen).
- **Same origin:** the portal calls `Uri.base.origin`; dev proxy is the existing `scripts/serve_web_preview.mjs` (no new script). Headers/CSP: `docs/05_QUALITY/WEB_PORTAL_SECURITY_HEADERS.md`; CSP also as a meta tag; CI builds with `--no-web-resources-cdn --csp`. Flutter 3.50 has no `--web-renderer`; CanvasKit is bundled locally. Relaxation needed: `style-src 'unsafe-inline'` (Flutter inserts styles) and `'wasm-unsafe-eval'`.
- **Backend (founder decision 3):** `Identity:Email:WebBaseUrl` adds the web link to the confirmation and reset emails; empty = no link; the text with `userId`/`code` stays for the app.
- **Accessibility:** semantics tree on from start; errors are live regions; Enter submits sign-in/reset; verified with Playwright through ARIA roles. Not tested with a real screen reader.
- **Open:** ADR-0010 rotation (launch prerequisite), hosting/domain, bundle budget (CI only prints sizes), stale hidden `<input>` elements stay in the DOM after leaving a form (Flutter text-input host; not investigated), settings stay behind the parent PIN gate as on mobile, no account-status endpoint (Cancel always offered).

- Angular `portal` removed (2026-12-30, cleanup PR).

## Related
F01 brief · ADR-0001, 0003, 0010, 0013 · SCAFFOLD.md · CODE_MAP.md
