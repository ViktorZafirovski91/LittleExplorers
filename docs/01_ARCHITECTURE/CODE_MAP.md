# Code Map
Hand-maintained index of reusable code. **Check it before creating anything new; update it in the same change that adds a public type, shared component or service.** One line each: name, path, purpose. Rules: `../03_ENGINEERING_STANDARDS/CODE_STANDARDS.md`.

## Backend (`backend/src/`)
| Name | Path | Purpose |
|---|---|---|
| `Result` | `LittleExplorers.SharedKernel/Result.cs` | Success/failure return type without exceptions |
| `{Module}Module` (Identity, Content, Learning, Billing, Media) | `LittleExplorers.Modules.{M}/{M}Module.cs` | Module entry: `Add{M}Module` (DI) and `Map{M}Endpoints` (routes) |
| `FamilyAccount`, `ChildProfile`, `ConsentRecord` | `LittleExplorers.Modules.Identity/Domain/Entities.cs` | Identity entities (F01) |
| `IdentityDb` | `LittleExplorers.Modules.Identity/Data/IdentityDb.cs` | EF Core context + migrations (`Data/Migrations`) |
| `IEmailSender` (`FileEmailSender` dev only) | `LittleExplorers.Modules.Identity/Email/EmailSender.cs` | Email abstraction; real provider TBD |
| `IProfileLimitProvider` | `LittleExplorers.SharedKernel/Profiles.cs` | Profile limit port used by profile create. Identity's `ConfiguredProfileLimitProvider` (`Services/Policies.cs`) is the fallback (TryAdd); Billing replaces it |
| `ReportNotePurger` / `ReportNotePurgeService` | `LittleExplorers.Modules.Content/Services/ReportNotePurger.cs` | Hourly: clears reader notes of resolved/rejected reports 12 months after closing (`Content:Reports:NoteRetentionMonths`) |
| `AccountPurger` | `LittleExplorers.Modules.Identity/Services/AccountPurger.cs` | Hard-deletes accounts after the 30-day grace |
| `RefreshTokenService`, `RefreshToken`, `RefreshTokenOptions` | `LittleExplorers.Modules.Identity/Services/RefreshTokens.cs`, `Domain/Entities.cs` | Stored opaque refresh tokens (SHA-256 only): single-use rotation, 20 s grace sibling, family revocation on reuse, legacy-ticket exchange (`Identity:LegacyRefreshTickets`), hourly purge (ADR-0010 S1) |
| `FamilyEndpoints.Status`, `AccountStatusResponse` | `LittleExplorers.Modules.Identity/Endpoints/FamilyEndpoints.cs`, `Contracts.cs` | `GET /api/v1/account/status` (bearer, auth rate-limit policy, 401 otherwise): `{emailConfirmed, deletionPending, deletionScheduledFor (UTC or null), pinSet}`; own family from the token only, no email or ids; scheduled = request + `Family:DeletionGraceDays` |
| `StaffRoles`, `IStaffDirectory` | `LittleExplorers.SharedKernel/Staff.cs` | Role names shared by Identity (issues) and Content (authorises); reviewer lookup port |
| `StaffBootstrapper`, `AdminEndpoints` | `LittleExplorers.Modules.Identity/Services/Staff.cs`, `Endpoints/AdminEndpoints.cs` | First Admin from config; Admin creates staff accounts |
| `ContentDb` | `LittleExplorers.Modules.Content/Data/ContentDb.cs` | Content tables + migrations (`Data/Migrations`) |
| `TranslationWorkflow` | `LittleExplorers.Modules.Content/Services/Workflow.cs` | Save/check/approve rules, revisions, independence rule; `Outcome` result type |
| `TranslationChecker`, `TranslationChecks` | `LittleExplorers.Modules.Content/Services/TranslationChecker.cs`, `Services/TranslationChecks.cs` | F02-R4 (ADR-0006): pure rule-based checker (numbers/units, glossary, structure, source_changed; findings never stored) and the service that computes reports/summaries on read and records append-only acknowledgements; gates `CheckAsync`/`ApproveAsync` (409 `checks_unacknowledged`) |
| `ReleasePublisher` | `LittleExplorers.Modules.Content/Services/ReleasePublisher.cs` | Builds immutable per-language releases from approved text |
| `ReleaseSigner`, `ReleaseSignature.Verify` | `LittleExplorers.Modules.Content/Services/ReleaseSigning.cs` | ES256 signing of release payloads (key from `Content:Signing:*`), verification helper, public key list (ADR-0004 addendum) |
| `ReleaseCatalog` | `LittleExplorers.Modules.Content/Services/ReleaseCatalog.cs` | Public catalog view of a release (premium questions title-only), lazy back-fill for old releases (ADR-0007 S1) |
| `IEntitlementReader`, `EffectiveEntitlement`, `EntitlementPlan`, `StubEntitlementReader` | `LittleExplorers.SharedKernel/Entitlements.cs` | Entitlement port (`HasPremiumAsync`, `GetAsync`) used by `/content/releases/{language}/latest\|{version}/full`; stub only in hosts without Billing (dev, tests) |
| `MediaDb`, `MediaAsset` | `LittleExplorers.Modules.Media/Data/MediaDb.cs`, `Domain/MediaAsset.cs` | Media register (schema `media`, ADR-0012 I2) + migration; referenced by other modules by id only |
| `ImageSanitizer`, `PlaceholderImage` | `LittleExplorers.Modules.Media/Services/` | Dependency-free PNG/JPEG/WebP check and metadata removal (rebuilds the container from an allow-list); deterministic placeholder PNG generator (placeholder art only) |
| `MediaUploads`, `IMediaStorage`, `LocalDiskMediaStorage`, `MediaEndpoints` | `LittleExplorers.Modules.Media/Services/`, `Endpoints/MediaEndpoints.cs` | Upload (JSON, Base64) and placeholder endpoints (`/cms/media`), local-disk store (storage/CDN is I5), image fetch by hash `/media/images/{hash}` (local testing only) |
| `RightsReview`, `/cms/media/rights-review` | `LittleExplorers.Modules.Media/Services/RightsReview.cs`, `Endpoints/MediaEndpoints.cs`; CMS `web/projects/cms/src/app/pages/rights-review.component.ts` | Read-only rights/expiry review (expired, expiring soon, incomplete rights); Withdraw reuses `/cms/media/{id}/withdraw` |
| `IMediaAssetCatalog`, `IMediaUsageReader`, `MediaAssetInfo`, `MediaVisibility` | `LittleExplorers.SharedKernel/Media.cs` | Ports between Content and Media: release asks the catalog for hash/size; fetch asks usage (public / premium-only / unused) from the latest published release per language, not the draft. `MediaUsageReader` (Content) implements the latter |
| `BillingDb`, `Entitlement`, `EntitlementAudit` | `LittleExplorers.Modules.Billing/Data/BillingDb.cs`, `Domain/Entities.cs` | Billing tables (schema `billing`, ADR-0009) + migrations (`Data/Migrations`; PostgreSQL trigger makes the audit table append-only); no cross-module FKs |
| `EntitlementResolver` | `LittleExplorers.Modules.Billing/Services/EntitlementResolver.cs` | Pure precedence rule (effective rows, highest plan, tie-breaks); the only place that decides which row wins |
| `EntitlementService` | `LittleExplorers.Modules.Billing/Services/EntitlementService.cs` | Implements `IEntitlementReader` (replaces the stub when Billing has a database); per-scope memo, no cross-request cache |
| `EntitlementChanges`, `Actor` | `LittleExplorers.Modules.Billing/Services/EntitlementChanges.cs` | Only writer of entitlement rows: grant / revoke / set expiry + exactly one audit row in one transaction (internal; S3 endpoints and provider adapters call it) |
| `PlanLimitProvider`, `PlanLimits` | `LittleExplorers.Modules.Billing/Services/PlanLimitProvider.cs` | Implements `IProfileLimitProvider` from the entitlement (Free 1, Premium 1, Family 4); registered with Replace when Billing has a database |
| `EntitlementEndpoints`, `EntitlementResponse` | `LittleExplorers.Modules.Billing/Endpoints/EntitlementEndpoints.cs` | `GET /api/v1/billing/entitlement`: own family from the token, plan/status/source/expiry/maxProfiles, no provider reference |
| `GrantEndpoints`, `BillingModule.AdminPolicy` | `LittleExplorers.Modules.Billing/Endpoints/GrantEndpoints.cs`, `BillingModule.cs` | Admin-only staff grant/revoke/expiry under `/api/v1/billing/admin` (reason required, expiry required and future, 400/403/404/409); validates then calls `EntitlementChanges`; role name from `StaffRoles`, no Identity reference |
| `ReportService`, `ReportEndpoints`, `ReportRateLimiter` | `LittleExplorers.Modules.Content/Services/ReportService.cs`, `Endpoints/ReportEndpoints.cs`, `Services/ReportRateLimit.cs` | F02-R8 error reports: public intake (`content-report` limiter, optional bearer), staff inbox/triage (`/cms/reports`) |
| `IProfileDirectory`, `IProfileDataEraser`, `IProfileDataExporter` (+ `ProfileLearningExport`, `ExportedProgress/Favorite/Event`), `ProfileInfo` | `LittleExplorers.SharedKernel/Profiles.cs` | Ports: does this profile belong to this family (implemented by Identity `ProfileDirectory`); erase a module's data for deleted profiles (called by `AccountPurger` and profile delete; Learning implements); export a module's per-profile data for `GET /family/export` (`IProfileDataExporter`, Learning implements: `LearningDataExporter`, capped by `Learning:ExportMaxRowsPerList`) |
| `IFamilyDirectory` | `LittleExplorers.SharedKernel/Families.cs` | Port: does this family exist (implemented by Identity `FamilyDirectory`); used by Billing grants |
| `LearningDb`, `ProgressEvent`, `QuestionProgress`, `Favorite` | `LittleExplorers.Modules.Learning/Data/LearningDb.cs`, `Domain/Entities.cs` | Learning tables (schema `learning`) + migrations (`Data/Migrations`); keyed by pseudonymous profile id |
| `EventValidator`, `ProgressRecorder` | `LittleExplorers.Modules.Learning/Services/` | Closed event schema (F04-R10) and idempotent event + aggregate recording |
| `LearningDataEraser`, `EventRetentionPurger` / `EventRetentionService` | `LittleExplorers.Modules.Learning/Services/LearningMaintenance.cs` | Erases learning rows with the profile; hourly delete of raw events after `Learning:EventRetentionMonths` (13) |
| `LearningEndpoints` | `LittleExplorers.Modules.Learning/Endpoints/LearningEndpoints.cs` | `/api/v1/learning/profiles/{id}/events\|favorites\|progress` (contract: `docs/02_FUNCTIONALITY/F04_DISCOVERY_LEARNING/LEARNING_API.md`) |
| CMS + public endpoints | `LittleExplorers.Modules.Content/Endpoints/` | `/api/v1/cms/...` (staff) and `/api/v1/content/releases/...` (anonymous catalog; `/full` needs login + entitlement) |
| `ContentApiFactory` | `backend/tests/LittleExplorers.Content.Tests/` | Test host with bootstrapped Admin and staff helpers |
| `Problems` | `LittleExplorers.SharedKernel/Problems.cs` | Validation-problem helper shared by all modules |
| `DbErrors` | `LittleExplorers.Modules.Content/Data/DbErrors.cs` | Detects unique-constraint violations (Postgres/SQLite) |
| `IdentityApiFactory` | `backend/tests/LittleExplorers.Identity.Tests/` | Test host (SQLite in memory, capturing email). `RotationHost` (same folder): SQLite file/WAL or scratch PostgreSQL (`LE_TEST_PG`) with an adjustable clock, for rotation/concurrency tests |
| `Program` | `LittleExplorers.Api/Program.cs` | Host: Swagger, `/health`, `/api/v1` group, wires modules |

## Web (`web/`)
| Name | Path | Purpose |
|---|---|---|
| `AppComponent` (cms) | `projects/cms/src/app/` | CMS shell: nav by capability, signed-in user, sign out |
| CMS API types | `projects/cms/src/app/models.ts` | Single file of API request/response types (until generated from OpenAPI) |
| `ApiClient` (cms) | `projects/cms/src/app/core/api-client.ts` | The only place with API URLs; includes `me` (roles from `GET /auth/me`, mapped to capabilities in `SessionService`) |
| `SessionService`, `authInterceptor`, `authGuard`/`adminGuard` | `projects/cms/src/app/core/` | Tokens (memory + sessionStorage), single shared refresh, 401 -> sign-in, route guards |
| `ReportCountService` | `projects/cms/src/app/core/report-count.service.ts` | Open-report count for the "Reports" nav badge |
| `errorMessage`, `AsyncState` | `projects/cms/src/app/core/errors.ts`, `async-state.ts` | ProblemDetails to text; loading/error/data signals for pages |
| `validateQuiz`, `StatusBadgeComponent` | `projects/cms/src/app/shared/` | Client mirror of server quiz rules; status badge |
| CMS pages | `projects/cms/src/app/pages/` | sign-in, question list/editor (+`TranslationPanelComponent`), review queue, report inbox (`report-inbox.component.ts`, F02-R8), categories, releases, admin |

## Mobile (`mobile/lib/`)
| Name | Path | Purpose |
|---|---|---|
| `WhyApp` | `main.dart` | App root with MK/EN localisation |
| `ApiClient` | `core/api_client.dart` | JSON client: bearer token, one refresh retry on 401 |
| `Tokens`, `contrastRatio`, `AppTheme.kid()/parent()` | `core/theme/design_tokens.dart`, `core/theme/app_theme.dart` | Explorer-world design tokens and the two themes (kids' room, grown-ups' room); min tap targets; chosen in `main.dart` by session mode (DP 06 stage 1) |
| `AccentTile`, `TileGrid`, `StarRow`, `onAccent` | `core/theme/kid_widgets.dart` | Kids' room building blocks: colour tile, responsive 2/3/4-column grid, result stars, AA text colour on an accent |
| `AvatarView`, `AvatarChoice`, `MascotPair`, `MascotEmptyState`, `drawableAvatar`, `drawnAvatars` | `core/theme/characters.dart` | Placeholder character art drawn in code (8 avatars, fallback explorer for unknown keys, fox-and-owl mascot, kids' empty state); the commissioned cast (DP 05) replaces only this file |
| `registerFontLicences` | `core/theme/font_licence.dart` | Shows the bundled Nunito OFL text on Flutter's licences page; font files in `mobile/assets/fonts/` |
| `TokenStore` (`SecureTokenStore`, `MemoryTokenStore`) | `core/token_store.dart` | Session token storage (platform keystore in production) |
| `AccountStatus`, `AccountsRepository.accountStatus()`, `showNote` | `features/accounts/models.dart`, `accounts_repository.dart`, `ui_helpers.dart` | `GET /account/status` client; Settings shows Cancel deletion only when pending (hidden on failure). `showNote` replaces the visible snackbar before showing the next (snackbars otherwise queue) |
| `AccountsRepository` / `ApiAccountsRepository` | `features/accounts/accounts_repository.dart` | F01 backend calls behind an interface (faked in tests) |
| `SessionController` | `features/accounts/session_controller.dart` | Sign-in state, profiles, parent/child mode |
| `showParentGate`, `requireParentGate` | `features/accounts/parent_gate.dart` | PIN gate dialog (F01-R5); use `showParentGate` before any settings/purchase screen; `requireParentGate` before profile add/edit/delete (D7: skips if `pinEnsured` or no PIN set yet) |
| `ExportScreen` | `features/accounts/export_screen.dart` | Family data export as copyable text (F01-R6); reached from Settings |
| Account screens | `features/accounts/*_screen(s).dart` | Login, register+confirm, profiles, profile form, settings, child home |
| `LocaleStore` (`SecureLocaleStore`, `MemoryLocaleStore`) | `core/locale_store.dart` | Remembers the first-launch language (F03-R1) |
| `BilingualStore` (`SecureBilingualStore`, `MemoryBilingualStore`) | `core/bilingual_store.dart` | Device-only parent on/off for the bilingual view (F03-R4) |
| `AppStorage`, `openStorage()` | `core/storage_factory.dart` (+ `_io`, `_web`) | Platform storage chosen by conditional import: Android/iOS file stores (path_provider), web memory stores (local test target only) |
| `WebTokenStore`, `WebLocaleStore`, `KeyValueStore`, `openSessionStorage()` | `core/web_token_store.dart`, `core/key_value_store.dart`, `core/web_storage.dart` (+ `_web`, `_stub`) | Web portal tokens (ADR-0014): access token in memory, refresh token in sessionStorage (`le_refresh`), cleared on sign-out; browser storage via `dart:js_interop`, no package. `flutter_secure_storage` is not used on web |
| `downloadTextFile`, `canDownloadFiles` | `core/file_download.dart` (+ `_web`, `_stub`) | Browser file download (Blob + anchor) used by the export screen; false off the browser |
| `PortalFrame`, `PortalRoutes` (landing routes + `/dashboard`), `ConfirmEmailLandingScreen`, `ResetPasswordLandingScreen` | `portal/portal_frame.dart`, `portal/portal_routes.dart`, `portal/landing_screens.dart` | Web parent portal: centred responsive column, hash-URL landing routes for the email links, no child mode (`WhyApp(portal: true)`, `isPortal` in `main.dart`; `--dart-define=PORTAL=false` restores the learning preview) |
| `EmailLinks`, `EmailOptions.WebBaseUrl` | `LittleExplorers.Modules.Identity/Email/EmailSender.cs` | Builds the web-portal links in confirmation/reset emails (`{WebBaseUrl}/#/confirm-email?userId=&token=`, `/#/reset-password?email=&token=`); config `Identity:Email:WebBaseUrl` |
| `BilingualScope` | `features/learning/bilingual_scope.dart` | Carries the setting to the question screen (default on without a scope) |
| `resolveLanguage`, `chooseContentLanguage`, `matchSupportedLanguage` | `features/language/locale_resolution.dart` | F03-R3 resolution order; F03-R6 fallback choice (use these, never re-implement) |
| `LanguagePickerScreen`, `showLanguageDialog`, `NotInYourLanguageLabel` | `features/language/language_ui.dart` | First-launch picker, later language change, fallback label |
| `RawResponse`, `ApiClient.getRaw` | `core/api_client.dart` | Undecoded GET (bytes + headers) for the content cache; `auth: false` for the anonymous catalog |
| `ContentRepository` / `ApiContentRepository` | `features/learning/content_repository.dart` | Loads a language release: cache first, conditional GET, checksum over raw bytes vs ETag, catalog or entitled `/full`, replay guard (ADR-0007 S2); faked in tests |
| `ReleaseCache` (`FileReleaseCache`, `MemoryReleaseCache`) | `features/learning/release_cache.dart` | On-device release store per language and tier (catalog / full); F07 swaps it for SQLite |
| `Release`, `Question`, `Levels`, `Category` | `features/learning/models.dart` | Parsed release; `Question.hasText` false = locked premium (title only) |
| `ContentLibrary`, `defaultBand` | `features/learning/library.dart` | Merges releases by question id with F03-R6 fallback; related questions (F04-R4); default level (F04-R2) |
| `LearningController` | `features/learning/learning_controller.dart` | Loading state, release pinned per session, pull-to-refresh |
| `CategoriesView`, `QuestionListScreen`, `QuestionTile`, `showLockedPrompt`, `QuestionScreen` | `features/learning/learning_screens.dart`, `question_screen.dart` | Browse and read screens; locked-item placeholder prompt (no purchase action) |
| `ContentLibrary.versions` | `features/learning/library.dart` | F03-R4/R5: the same question id in every language with text, learning language first; drives the language switch and "Both" view on `QuestionScreen` |
| `ContentLibrary.dailyQuestion` | `features/learning/library.dart` | F04-R1 daily question: free question with text, lowest hash of (local date, id); same for everyone, works offline (S4) |
| `ActivityController`, `FavoriteOutcome`, `LoadState` | `features/learning/activity_controller.dart` | Per-profile favourites, progress and the privacy-safe event queue: client-generated event ids reused on retry, batches of 50, flushed on next event, app resume and progress screen; `discardPending` drops a deleted profile's or the account's unsent events (S4, S6) |
| `SessionController.onDataErased` | `features/accounts/session_controller.dart` | Callback fired after a profile or the account is deleted; `main.dart` wires it to `ActivityController.discardPending` (S6) |
| `LearningRepository` / `ApiLearningRepository`, `PendingEventStore` (`FilePendingEventStore`, `MemoryPendingEventStore`) | `features/learning/activity_repository.dart` | Learning API calls behind an interface (faked in tests); persisted unsent events (ids, types, counts only) (S4) |
| `ReportRepository` / `ApiReportRepository`, `ReportReason`, `reportProblem` dialog | `features/learning/report_repository.dart`, `report_dialog.dart` | Reader "Report a problem" (F02-R8): fixed reasons, POST question id + locale + reason code only; button on the question screen when `ActivityController.reports` is set |
| `Progress`, `QuizScore`, `QuestionProgress`, `EventType`, `PendingEvent` | `features/learning/activity_models.dart` | Learning API shapes; closed event enum (F04-R10) (S4) |
| `QuizScreen` | `features/learning/quiz_screen.dart` | F04-R5 quiz: multiple choice and true/false, instant device-side feedback, "x of y", retakes, no pass/fail (S4) |
| `FavoritesScreen` | `features/learning/favorites_screen.dart` | F04-R6 favourites list, newest first; heart on the question view lives in `question_screen.dart` (S4) |
| `ProgressScreen` | `features/learning/progress_screen.dart` | F04-R7 child progress: explored, quizzes, per-category bars; no streaks or rewards (S4) |
| `foldForSearch`, `searchTokens` | `features/learning/search_fold.dart` | Cyrillic/Latin folding to one Latin skeleton ("zosto" = "зошто"); the shared spec for the web port; pure, no I/O (S5, F03-R8) |
| `SearchIndex` | `features/learning/search_index.dart` | In-memory search over the library: word-prefix, all words must match, ranked title > short answer > tags; locked questions by title only (S5, F04-R8) |
| `SearchScreen` | `features/learning/search_screen.dart` | Typed search UI; the query stays in the widget (never sent, stored or logged); opened from the home body (S5) |
| `buildDashboard`, `DashboardPeriod`, `DashboardSummary` | `features/dashboard/dashboard_builder.dart` | F05 pure per-child aggregation (explored, quizzes, categories, last activity, recent favourites/quizzes) for 7 / 30 days / all; period filter on `lastOpenedAt` (known data limit, see `MOBILE_SLICE_PLAN.md`) |
| `ImageService`, `ImageStore` (`FileImageStore`/`MemoryImageStore`), `RemoteImage`, `ImageRef` | `mobile/lib/core/images/*`, `features/learning/models.dart` | ADR-0012 I4: hash-verified lazy image load, LRU disk/memory cache, flat placeholder; `ImageServiceScope` wired in `main.dart` |
| `DashboardController` | `features/dashboard/dashboard_controller.dart` | F05 in-memory state: one progress + favourites request pair per own profile id; period choice; `reset` on sign-out |
| `DashboardScreen` | `features/dashboard/dashboard_screen.dart` | F05 parent dashboard (on the web portal as the landing screen with `portal: true`, catalog titles only, PIN gate on export/settings): child cards, period chips, entries to profile edit, language, export, account settings/deletion; opened from `ProfilesScreen` behind `showParentGate` (key `open-dashboard`) |
| `reportableQuestions`, `filterReportable`, `ReportPickerScreen` | `features/dashboard/report_picker_builder.dart`, `report_picker_screen.dart` | F05-R5 (M2): questions a child opened (newest first, locked/missing left out, title in the learning language or the served fallback), title filter (Cyrillic/Latin folded; 50 recent, search reaches all); picker reuses `reportProblem` (returns the outcome) and `ReportRepository`; button `dash-report-<id>` on each card when `DashboardScreen.reports` is set |
| ARB files | `l10n/app_en.arb`, `app_mk.arb` | UI strings (single source for strings) |

## Shared contracts
None yet. API types come from the OpenAPI spec (generated), not hand-written copies.
