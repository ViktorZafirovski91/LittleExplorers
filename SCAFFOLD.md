# Repository scaffold

| Path | What | Verify |
|---|---|---|
| `backend/` | ASP.NET Core 8 modular monolith (Api + 5 modules + SharedKernel), architecture tests forbid cross-module references | `cd backend && dotnet test` |
| `web/` | Angular 18 workspace: `cms` (content studio); the former Angular `portal` was removed (ADR-0014, parent portal is Flutter web in `mobile/`) | `cd web && npx ng test cms --no-watch` (set `CHROME_BIN`) |
| `mobile/` | Flutter app with MK/EN localisation skeleton (ARB, F03) | `cd mobile && flutter analyze && flutter test` |
| `docker-compose.yml` | Local PostgreSQL (needs `.env`, see `.env.example`) | `docker compose up -d` |

The scaffold contains no business logic; features follow the approved briefs in `docs/02_FUNCTIONALITY/`.
Parent portal: Flutter web inside `mobile/` ([ADR-0014](docs/01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0014-f01-parent-web-portal-flutter-web.md)); hosting and domain are not decided.

## Run backend + app together locally (verified 2026-12-09)
1. Database: `docker compose up -d` (or any PostgreSQL 16), then apply the migration:
   `cd backend/src/LittleExplorers.Modules.Identity && ConnectionStrings__Identity="Host=localhost;Database=littleexplorers;Username=littleexplorers;Password=<your .env password>" dotnet ef database update` (install once: `dotnet tool install -g dotnet-ef --version 8.0.11`).
2. API (Development writes emails to files instead of sending them):
   `ConnectionStrings__Identity=... Identity__Email__OutboxPath=/tmp/le-outbox ASPNETCORE_URLS=http://localhost:5000 dotnet run --project backend/src/LittleExplorers.Api --no-launch-profile`
3. App: `cd mobile && flutter run --dart-define=API_BASE_URL=http://10.0.2.2:5000` (Android emulator; use your computer's LAN address on a phone). The confirmation email appears as a file in the outbox folder: copy the account ID and code into the app.
4. Automated live check of the app's networking code against the running API (the profile limit comes from the Billing plan, Free = 1; the test adapts to any limit):
   `LIVE_API=http://localhost:5000 LIVE_OUTBOX=/tmp/le-outbox flutter test test_live`
5. CMS (Angular, `web/projects/cms`): the API has no CORS, so the dev server proxies `/api` to `http://localhost:5000` (`web/projects/cms/proxy.conf.json`, wired in `angular.json`). Create the first Admin by setting `Identity__BootstrapAdmin__Email` and `Identity__BootstrapAdmin__Password` (environment variables, not files) when starting the API, and apply the Content migration too (`ConnectionStrings__Content=... dotnet ef database update` in `backend/src/LittleExplorers.Modules.Content`). Then `cd web && npx ng serve cms` and open http://localhost:4200 (sign in as that Admin; create other staff on the Staff page). Tests: `cd web && CHROME_BIN=<chromium> npx ng test cms --watch=false --browsers=ChromeHeadlessCI` (the CI launcher in `web/karma.conf.js` adds `--no-sandbox`, needed when running as root).

### Web portal (parent portal, ADR-0014)
`flutter build web` produces the **parent portal**: account screens only (register, email-confirm and password-reset landing routes, sign-in/out, profiles, PIN, export download, deletion and cancel); no child mode. Build with `--dart-define=PORTAL=false` for the old local preview below, which keeps the learning screens on web.
- URLs use Flutter's default **hash strategy** (no server rewrite rules needed): `/#/confirm-email?userId=..&token=..`, `/#/reset-password?email=..&token=..`. The backend writes these links into the confirmation and reset emails when `Identity__Email__WebBaseUrl` is set (e.g. `http://127.0.0.1:8080`; empty = no link, mobile code only; the `userId:`/`code:` lines stay in the text for the app).
- The portal calls the origin that served it (`Uri.base.origin`); the API has no CORS, so serve it through the dev proxy `scripts/serve_web_preview.mjs`, which serves `mobile/build/web` and proxies `/api` to the API (same origin, no browser flags):
```
cd mobile && flutter build web --release --no-web-resources-cdn --csp
Identity__Email__OutboxPath=/tmp/le-outbox Identity__Email__WebBaseUrl=http://127.0.0.1:8080 ...   # start the API as in step 2 above
node scripts/serve_web_preview.mjs        # http://127.0.0.1:8080 -> /api to http://localhost:5000
```
Open the confirmation link from the file in the outbox. Tokens: access token in memory, refresh token in `sessionStorage` (`le_refresh`); `flutter_secure_storage` is not used on web. Live browser check: `OUTBOX=/tmp/le-outbox NODE_PATH=$(npm root -g) node scripts/web_portal_e2e.js` (Playwright, drives the semantics tree; manual, not in CI). Headers/CSP template for a host: `docs/05_QUALITY/WEB_PORTAL_SECURITY_HEADERS.md`.

### Web preview (local testing only)
A browser build of the mobile app **with child mode** for testing without a phone (`--dart-define=PORTAL=false`). It settles no offline or hosting decision, and web storage is in memory (a reload re-downloads content and drops pending events). Start the API on `http://localhost:5000`, then:
```
cd mobile && flutter build web --release --no-web-resources-cdn --dart-define=PORTAL=false --dart-define=API_BASE_URL=http://localhost:8080
node scripts/serve_web_preview.mjs        # http://127.0.0.1:8080, proxies /api to API_TARGET (default http://localhost:5000); PORT overrides the port
```
The script only binds to 127.0.0.1. Self-check: `node --test scripts/serve_web_preview.test.mjs`. It is a local tool: it forwards the Authorization header to API_TARGET, so keep API_TARGET on localhost, and do not expose the port.

### Demo seed (local testing only)
`scripts/seed_demo.py` fills a **local** API with demo data through its public HTTP API (Python 3 standard library only). It creates a second staff user (`reviewer@example.test`, Reviewer) so approvals are independent (Admin writes, Reviewer checks and approves), 5 categories, 20 questions (MK source text + EN translation, free and premium, all three age bands, 2-3 quiz items each). The three texts per question are cumulative layers (ADR-0011): layer 1 is the simple story, layers 2 and 3 only add new information, and every quiz item carries a `layer` (1..3, at least one layer-1 item per question); the script's validation rejects repeated sentences between layers and a bad or MK/EN-mismatched layer, publishes releases for `mk` and `en`, and registers the demo family `demo@example.test` (parent PIN `1234`, profiles "Demo A" and "Demo B", Family plan grant). The content is `scripts/seed_data/demo_content.json`: demo content, not for release, no native Macedonian review, source citations not checked.
```
export Identity__BootstrapAdmin__Email=... Identity__BootstrapAdmin__Password=...   # same values the API was started with
export DEMO_OUTBOX_PATH=/tmp/le-outbox       # the API's Identity__Email__OutboxPath (the e-mail code is read from there)
python3 scripts/seed_demo.py [--api-url http://localhost:5000] [--no-premium]
python3 -I -m unittest discover -s scripts -p test_seed_demo.py     # self-test against a stub server, no API needed
```
- Safety: the script refuses any API host except exactly `localhost`, `127.0.0.1` or `::1` (no override flag; userinfo and lookalike hosts are rejected). Secrets come only from environment variables and are never printed. Optional: `DEMO_REVIEWER_PASSWORD`, `DEMO_FAMILY_PASSWORD` (documented local-only defaults otherwise).
- Re-running skips everything that exists and resumes an interrupted run. It does not overwrite edited content.
- `--no-premium` skips the Family grant to test the lock (the free plan then allows one profile, so only "Demo A" is created). A family that already has the plan keeps it: reset the database to start over.
- Releases are write-once and cannot be deleted through the API; to remove demo data, reset the local database (`docker compose down -v`).

### Question images (ADR-0012 slice I2, placeholder art only)
Staff upload through `POST /api/v1/cms/media` (JSON, Base64) or create generated placeholder art through `POST /api/v1/cms/media/placeholder`; files go to the local folder `Media:StoragePath` (default `media-store`, git-ignored, local testing only). A release that contains placeholder art is refused unless `Content__Images__AllowPlaceholders=true` (set it for local development; leave it off everywhere else). `Content__Images__RequireImage=true` makes an image mandatory for every question and category (default off). Apply the Media migration like the others (`ConnectionStrings__Media=... dotnet ef database update` in `backend/src/LittleExplorers.Modules.Media`).

## Behind a reverse proxy: forwarded headers
Per-IP rate limits (content error reports, auth endpoints) use the client address. Behind a proxy, set the `ForwardedHeaders` config section so the API trusts the proxy's `X-Forwarded-For`/`X-Forwarded-Proto`; otherwise every client shares the proxy IP. Unset, only loopback proxies are trusted (nothing else is ever trusted implicitly).
- `ForwardedHeaders:KnownProxies` list of proxy IPs, `ForwardedHeaders:KnownNetworks` list of CIDRs (for example a load balancer subnet), `ForwardedHeaders:ForwardLimit` integer >= 1 (default 1; raise only for a chain of trusted proxies).
- Environment variables: `ForwardedHeaders__KnownProxies__0=10.1.2.3`, `ForwardedHeaders__KnownNetworks__0=172.16.0.0/12`, `ForwardedHeaders__ForwardLimit=1`. Configured entries are added to the loopback default.
- An invalid IP, CIDR or limit stops startup with a message naming the key and value. Have the proxy overwrite (not append to) client-supplied `X-Forwarded-For`.
- The proxy and its address are not chosen yet (hosting is an open decision); this only provides the switch.

## CI (GitHub Actions)
Workflows in `.github/workflows/` run on pull requests and pushes to `master`, using the same commands as above: `backend.yml` (`dotnet build` + `dotnet test`), `web.yml` (`ng build cms` and headless `ng test cms`), `mobile.yml` (`flutter analyze` + `flutter test` + `flutter build web`, plus a `build-web-portal` job: `--csp` build and bundle size; `test_live` is not run, it needs a live API) and `duplication.yml` (`scripts/check_duplication.sh`). Each app workflow only triggers when its own folder changes.
