# Repository scaffold

| Path | What | Verify |
|---|---|---|
| `backend/` | ASP.NET Core 8 modular monolith (Api + 5 modules + SharedKernel), architecture tests forbid cross-module references | `cd backend && dotnet test` |
| `web/` | Angular 18 workspace: `portal` (parent portal, SSR) and `cms` (content studio) | `cd web && npx ng test portal --no-watch` (set `CHROME_BIN`) |
| `mobile/` | Flutter app with MK/EN localisation skeleton (ARB, F03) | `cd mobile && flutter analyze && flutter test` |
| `docker-compose.yml` | Local PostgreSQL (needs `.env`, see `.env.example`) | `docker compose up -d` |

The scaffold contains no business logic; features follow the approved briefs in `docs/02_FUNCTIONALITY/`.
Not yet decided (see ADR-0001 / briefs): parent-portal stack (Angular vs Flutter Web).
