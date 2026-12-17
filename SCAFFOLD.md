# Repository scaffold

| Path | What | Verify |
|---|---|---|
| `backend/` | ASP.NET Core 8 modular monolith (Api + 5 modules + SharedKernel), architecture tests forbid cross-module references | `cd backend && dotnet test` |
| `web/` | Angular 18 workspace: `portal` (parent portal, SSR) and `cms` (content studio) | `cd web && npx ng test portal --no-watch` (set `CHROME_BIN`) |
| `mobile/` | Flutter app with MK/EN localisation skeleton (ARB, F03) | `cd mobile && flutter analyze && flutter test` |
| `docker-compose.yml` | Local PostgreSQL (needs `.env`, see `.env.example`) | `docker compose up -d` |

The scaffold contains no business logic; features follow the approved briefs in `docs/02_FUNCTIONALITY/`.
Not yet decided (see ADR-0001 / briefs): parent-portal stack (Angular vs Flutter Web).

## Run backend + app together locally (verified 2026-12-09)
1. Database: `docker compose up -d` (or any PostgreSQL 16), then apply the migration:
   `cd backend/src/LittleExplorers.Modules.Identity && ConnectionStrings__Identity="Host=localhost;Database=littleexplorers;Username=littleexplorers;Password=<your .env password>" dotnet ef database update` (install once: `dotnet tool install -g dotnet-ef --version 8.0.11`).
2. API (Development writes emails to files instead of sending them):
   `ConnectionStrings__Identity=... Identity__Email__OutboxPath=/tmp/le-outbox ASPNETCORE_URLS=http://localhost:5000 dotnet run --project backend/src/LittleExplorers.Api --no-launch-profile`
3. App: `cd mobile && flutter run --dart-define=API_BASE_URL=http://10.0.2.2:5000` (Android emulator; use your computer's LAN address on a phone). The confirmation email appears as a file in the outbox folder: copy the account ID and code into the app.
4. Automated live check of the app's networking code against the running API (needs `Identity__DefaultProfileLimit=2`):
   `LIVE_API=http://localhost:5000 LIVE_OUTBOX=/tmp/le-outbox flutter test test_live`
5. CMS (Angular, `web/projects/cms`): the API has no CORS, so the dev server proxies `/api` to `http://localhost:5000` (`web/projects/cms/proxy.conf.json`, wired in `angular.json`). Create the first Admin by setting `Identity__BootstrapAdmin__Email` and `Identity__BootstrapAdmin__Password` (environment variables, not files) when starting the API, and apply the Content migration too (`ConnectionStrings__Content=... dotnet ef database update` in `backend/src/LittleExplorers.Modules.Content`). Then `cd web && npx ng serve cms` and open http://localhost:4200 (sign in as that Admin; create other staff on the Staff page). Tests: `cd web && CHROME_BIN=<chromium> npx ng test cms --watch=false --browsers=ChromeHeadlessCI` (the CI launcher in `web/karma.conf.js` adds `--no-sandbox`, needed when running as root).

## Behind a reverse proxy: forwarded headers
Per-IP rate limits (content error reports, auth endpoints) use the client address. Behind a proxy, set the `ForwardedHeaders` config section so the API trusts the proxy's `X-Forwarded-For`/`X-Forwarded-Proto`; otherwise every client shares the proxy IP. Unset, only loopback proxies are trusted (nothing else is ever trusted implicitly).
- `ForwardedHeaders:KnownProxies` list of proxy IPs, `ForwardedHeaders:KnownNetworks` list of CIDRs (for example a load balancer subnet), `ForwardedHeaders:ForwardLimit` integer >= 1 (default 1; raise only for a chain of trusted proxies).
- Environment variables: `ForwardedHeaders__KnownProxies__0=10.1.2.3`, `ForwardedHeaders__KnownNetworks__0=172.16.0.0/12`, `ForwardedHeaders__ForwardLimit=1`. Configured entries are added to the loopback default.
- An invalid IP, CIDR or limit stops startup with a message naming the key and value. Have the proxy overwrite (not append to) client-supplied `X-Forwarded-For`.
- The proxy and its address are not chosen yet (hosting is an open decision); this only provides the switch.

## CI (GitHub Actions)
Workflows in `.github/workflows/` run on pull requests and pushes to `master`, using the same commands as above: `backend.yml` (`dotnet build` + `dotnet test`), `web.yml` (`ng build` and headless `ng test` for portal and cms), `mobile.yml` (`flutter analyze` + `flutter test`; `test_live` is not run, it needs a live API) and `duplication.yml` (`scripts/check_duplication.sh`). Each app workflow only triggers when its own folder changes.
