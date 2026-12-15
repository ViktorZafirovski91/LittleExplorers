# Release-build device testing over an https tunnel

Why: a **release** build cannot call the default `http` API address (Android blocks cleartext, iOS ATS blocks `http`; see [device test plan](MOBILE_DEVICE_TEST_PLAN.md) section 3, TC-00). A temporary https tunnel to the backend on your computer gives the phone an https address **without any hosting decision**. This is for testing only: hosting, the permanent API address and any cleartext policy stay Viktor's open decision ([DP-03](../01_ARCHITECTURE/DECISION_PAPERS/03_HOSTING_AND_API_ADDRESS.md)). Nothing in the repository changes for this: the app already reads the address at build time (`mobile/lib/main.dart`, `String.fromEnvironment('API_BASE_URL')`; default `http://10.0.2.2:5000` is unchanged).

**Privacy:** the tunnel makes your local API reachable from the internet while it runs. Use test data only (nicknames, throwaway e-mails; never real child data), keep the URL to yourself, and stop the tunnel when you finish. Use a throwaway Admin password you will not reuse (it is visible in shell history and the process list), and note the API runs in Development mode while exposed. Do not put the tunnel URL, tokens or passwords in the repository, a PR or a ticket.

## What you need (Viktor's hands)
- A computer with Docker (or PostgreSQL 16), .NET 8 SDK and Flutter SDK, plus a tunnel tool, installed once: [`cloudflared`](https://developers.cloudflare.com/cloudflare-one/connections/connect-networks/downloads/) (quick tunnels need no account) or [`ngrok`](https://ngrok.com/download) (free account and auth token).
- The phone, connected by USB (or wireless debugging) with developer mode on, to install the APK. The phone needs internet, not the same Wi-Fi.

## Steps
1. **Database and backend.** Follow [SCAFFOLD.md](../../SCAFFOLD.md) "Run backend + app together locally" steps 1-2, and also apply the Content, Learning and Billing migrations (`dotnet ef database update` in each module folder with `ConnectionStrings__Content`, `__Learning`, `__Billing`; they fall back to the Identity connection string when unset, so one connection string is enough at runtime). Start the API with a bootstrap Admin (needed for the grant in step 6) and the e-mail outbox folder:
   ```
   ConnectionStrings__Identity="Host=localhost;Database=littleexplorers;Username=littleexplorers;Password=<your .env password>" \
   ASPNETCORE_ENVIRONMENT=Development Identity__Email__OutboxPath=/tmp/le-outbox \
   Identity__BootstrapAdmin__Email=<admin e-mail> Identity__BootstrapAdmin__Password=<strong password> \
   ASPNETCORE_URLS=http://localhost:5000 dotnet run --project backend/src/LittleExplorers.Api --no-launch-profile
   ```
   Check: `curl http://localhost:5000/` answers (any HTTP status).
2. **Start the tunnel** in a second terminal and copy the `https://...` address it prints:
   - cloudflared: `cloudflared tunnel --url http://localhost:5000` (address looks like `https://<random>.trycloudflare.com`).
   - ngrok: `ngrok http 5000` (address in the "Forwarding" line).
   Check from any browser or `curl https://<tunnel address>/`: it reaches your backend. Use the address **without a trailing slash**. Quick-tunnel addresses change on every restart; if you restart the tunnel, rebuild the app (step 3).
3. **Build the release APK with the tunnel address:**
   ```
   cd mobile && flutter build apk --release --dart-define=API_BASE_URL=https://<tunnel address>
   ```
   The APK is `mobile/build/app/outputs/flutter-apk/app-release.apk`. (iOS: `flutter build ios --release --dart-define=API_BASE_URL=...` needs a Mac, a signing team and a device profile; Android is the quick path.) Record the address host (not secrets) in the results sheet's `API_BASE_URL` field.
4. **Install on the phone:** `adb install -r mobile/build/app/outputs/flutter-apk/app-release.apk` (or copy the file to the phone and open it, allowing installs from that source).
5. **Register and confirm (TC-00).** In the app register account A. The confirmation e-mail is a file in the outbox folder (`/tmp/le-outbox`): copy the account ID and code into the app, then sign in. TC-00 passes only when sign-in works on the release build; otherwise record the exact error.
6. **Seed a Family grant (account B, for the profile limit and premium tests).** Register and confirm account B in the app first; its **account ID is the family ID**. Then, on the computer:
   ```
   TOKEN=$(curl -s -X POST http://localhost:5000/api/v1/auth/login -H 'Content-Type: application/json' \
     -d '{"email":"<admin e-mail>","password":"<admin password>"}' | sed -E 's/.*"accessToken":"([^"]+)".*/\1/')
   curl -X POST http://localhost:5000/api/v1/billing/admin/families/<account B id>/grants \
     -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
     -d '{"plan":"Family","source":"manual","expiresAt":"2027-12-31T00:00:00Z","reason":"device testing"}'
   ```
   `201` means granted; the response has the entitlement `id`. In the app, refresh content (or sign out and in). To re-lock for TC-F04-10: `POST /api/v1/billing/admin/entitlements/<id>/revoke` with `{"reason":"device testing"}` and the same bearer header. Free allows 1 profile, Family 4. If the login path or response differs, check `backend/src/LittleExplorers.Modules.Identity/Endpoints/AuthEndpoints.cs` and `GrantEndpoints.cs`.
7. **Content:** create and publish a release as the test plan's prerequisite 4 requires, with the CMS (`cd web && npx ng serve cms`, signs in as the bootstrap Admin; it proxies `/api` to localhost:5000, so it does not need the tunnel).
8. **Finish:** stop the tunnel (Ctrl+C) and the API; delete the outbox folder and the test database if it holds anything you do not want to keep.

## Troubleshooting
- 500 when registering: the API was not started with `ASPNETCORE_ENVIRONMENT=Development` (the file e-mail sender is Development-only).
- App shows a network error right after install: the APK was built without `--dart-define`, or with a stale tunnel address; rebuild.
- Tunnel works in the browser but not in the app: confirm the address starts with `https://` and has no path or trailing slash.
- 401 from the grant call: the account is not an Admin (bootstrap variables were missing at API start) or the token was not read; print `$TOKEN`.
- Quick-tunnel services may be rate limited or slow; ngrok with an account is steadier.
