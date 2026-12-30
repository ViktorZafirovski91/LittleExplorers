# Learning API contract (F04 slice S3, backend)
Source of truth for the mobile client until the OpenAPI spec is generated. Design: `../../01_ARCHITECTURE/ARCHITECTURE_DECISIONS/ADR-0007-f04-learning-module.md` (sections 3-5, S3 notes). Code: `backend/src/LittleExplorers.Modules.Learning/`.

**Common rules.** Base `/api/v1/learning/profiles/{profileId}`. `Authorization: Bearer <access token>` required (401 without). The family comes from the token; a `profileId` that is not one of the family's profiles answers **404** (same as a missing one). JSON is camelCase; timestamps are ISO 8601 UTC. Validation errors are RFC 7807 `400` problem details. Question ids are the language-neutral GUIDs of the release; unknown or archived ids are accepted. Search is client-side and never reaches this API.

## `POST /events` (batch, idempotent)
Body: `{ "events": [ <event>, ... ] }`, 1 to 50 events. Unknown JSON members anywhere (including at the top level) answer 400: this is the privacy contract (F04-R10). One invalid event rejects the whole batch (400, nothing stored); the client must fix or drop it.

| Field | Type | Rules |
|---|---|---|
| `id` | GUID | Client-generated, the idempotency key (unique per profile). Reuse the same id when retrying. |
| `type` | string | `question_opened`, `related_question_opened`, `quiz_started`, `quiz_completed`, `favorite_added` |
| `questionId` | GUID | required |
| `language` | string | 2-3 lower-case letters (the content language shown, e.g. `mk`, `en`) |
| `occurredAt` | ISO timestamp | required; clamped to receive time (never in the future) and to at most 90 days back |
| `fromQuestionId` | GUID | required for `related_question_opened`, forbidden otherwise |
| `meaningfullyViewed` | bool | optional, only on the two `*_opened` types (see below) |
| `correct`, `total` | int | required for `quiz_completed` only; `1 <= total <= 50`, `0 <= correct <= total` |

Any field not listed for a type is rejected. Response `200`: `{ "accepted": n, "duplicates": m }`; repeated ids are counted as duplicates and change nothing (safe to resend a whole batch after a timeout).

**Meaningfully viewed (F04-R7, assumption, ADR-0007 open question 1).** The client decides; send **one** `question_opened` (or `related_question_opened`) per screen visit, when the child leaves the screen or the app goes to background, with `meaningfullyViewed: true` if they stayed 15 s in the foreground or scrolled to the end of the shown level. The server also treats `quiz_started` and `quiz_completed` as meaningful. A plain open only increments `openCount`.

**Quiz flow.** Feedback is computed on the device from the release. Send `quiz_started` when the quiz opens and `quiz_completed` with the score when the last item is answered; retakes send a new `quiz_completed`. `favorite_added` is analytics only: it does not create the favourite (use the PUT below) and does not touch progress.

## Favourites
- `PUT /favorites/{questionId}` → `204` (idempotent). `409` when the profile has 500 favourites (`Learning:MaxFavoritesPerProfile`). `403` for a premium-only question when the family has no entitlement.
- `POST /events` may answer `409` (`Retry-After: 1`) if parallel writers of one profile exhausted the server's retries; nothing was stored, resend the same batch. All learning endpoints answer `429` past `Learning:RequestsPerMinute` (default 300; a school or carrier can put many families behind one address) per client address.
- `DELETE /favorites/{questionId}` → `204` (idempotent).
- `GET /favorites` → `200 { "items": [ { "questionId": GUID, "addedAt": ts } ] }`, newest first.
Favourites are keyed by question id, so they survive restarts, reinstalls and language changes.

## `GET /progress`
```json
{ "totals": { "questionsOpened": 0, "questionsMeaningfullyViewed": 0, "quizzesCompleted": 0, "quizAttempts": 0, "favorites": 0 },
  "questions": [ { "questionId": "GUID", "categoryId": null, "firstOpenedAt": "ts|null", "lastOpenedAt": "ts|null", "openCount": 0,
                   "meaningfullyViewedAt": "ts|null",
                   "quiz": { "attempts": 1, "total": 3, "bestCorrect": 3, "latestCorrect": 2, "latestQuizAt": "ts" } } ] }
```
`quiz` is null until a quiz was completed. `bestCorrect` restarts if the quiz size (`total`) changes between releases; `latestCorrect` and `latestQuizAt` follow event time, not arrival order: `latestQuizAt` is the `occurredAt` (clamped as for events) of the newest `quiz_completed` for that question, and is the time the parent dashboard (F05) uses for exact 7/30-day quiz counts. It is per question, not per attempt, so a period count is "questions whose latest quiz falls in the period". Added after S3; clients must treat a missing `latestQuizAt` (older server) as unknown. `categoryId` is **null for now** (no Content lookup port yet), so "categories explored" is not in `totals`; derive it on the device from the release for the child's screen. Newest activity first, no paging in the MVP.

## Not in this API
No search endpoint or search events (queries stay on the device); no rewards; no per-category pack data (F07); no F03-R6 demand counter (ADR-0007 open question 7).
