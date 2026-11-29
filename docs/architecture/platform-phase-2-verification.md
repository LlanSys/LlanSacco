# Platform Phase 2 — Verification (29 November 2026)

**Status: CLOSED locally**, with two cloud-dependent items moved to the platform Phase 4 deployment smoke (see "Deferred"). The run also covers the log-safety part of platform Phase 3 required before production-readiness Phase 2 ([cross-plan order](../../PLAN_EXECUTION_STRATEGY.md#9-cross-plan-order)).

**Environment:** the local Docker stack (API, Blazor, PostgreSQL 17, RabbitMQ, Redis, Azurite, Seq) built from `main` plus this change. All accounts belong to the fictional Jamii reference SACCO.

## Gate evidence

| Gate item | How it was exercised | Result |
| --- | --- | --- |
| Profile picture upload (Azurite blob) | A member uploaded a 2×2 PNG through `POST /iam/users/me/profile-picture`, then downloaded it from `/profile-picture/content` | Stored in Azurite (`profile-images` container), served back as `image/png`, and the bytes were identical to the upload |
| Upload content validation | A text file declared as `image/png` | **Defect found and fixed.** Before the fix it was accepted, stored and served back as `image/png`, because only the declared type was checked. Now the bytes must match the declared JPEG/PNG/WebP signature (`ProfilePictureSignature`): 422 "Profile picture content is not a valid JPEG, PNG, or WebP image." A wrong declared type still gets the original 422 |
| User-facing errors | Validation failure, malformed JSON, unknown loan, missing permission; unhandled exceptions reviewed in `ApiExceptionHandler` | Validation: 400 ProblemDetails with field errors and `VALIDATION_ERROR`. Business rule: 422 with a plain detail. Not found: 404 `NOT_FOUND`. Unhandled: fixed generic message, no exception text. Every ProblemDetails carries a `traceId` |
| Lookup cache (HybridCache with generation keys) | Department list read twice, one department renamed, read again, name restored, read again; database queries counted per step from the API log | Reads served from the cache issued **no** department query. The first read after each update queried the database and returned the new name, so invalidation works. A temporary `departments.view/edit` grant to the Jamii Member Officer was revoked afterwards |
| Outbox publish (RabbitMQ) | Already proven by the Phase 1 runs (consent → Banking reservation, restore replay) and by loan-disbursement ledger posting on 29 November | One delivery per message, outboxes drained, consumer side effects applied once |
| **Logs are safe** (platform Phase 3) | Container log (the same events go to Seq) scanned after sign-ins, TOTP verification, a profile upload and onboarding a new fictional member | **Two defects found and fixed** (below). After the fix: 0 passwords, 0 TOTP codes, 0 tokens; the new member's email, phone, national ID and date of birth do not appear; every SQL parameter is logged as `'?'` (621 parameters, 0 values) |

## Defects fixed in this change

1. **SQL parameter values were logged in Development and Staging.** `EnableSensitiveDataLogging()` was on for the IAM, Shared and ControlPlane contexts whenever the environment was Development **or Staging**. The local log held member national IDs, phone numbers, emails and one `TotpSecret` value. It is now an explicit opt-in, `Persistence:EnableSensitiveDataLogging`. It defaults to `false`, is honoured only in Development, and is never on in Staging (`SensitiveDataLogging`, unit tested).
2. **Request-body logging masked credentials but not personal data.** Sign-in bodies logged the email user name, and onboarding bodies would log national IDs and phone numbers. `LoggingMiddleware` now also masks `email`, `userName`, `phone`/`phoneNumber`/`mobile`, `nationalId`/`identificationNumber`/`idNumber`, `dateOfBirth` and `kraPin` at any depth (unit tested). This matches `PiiDestructuringPolicy`.
3. **Profile picture content was not inspected** (see the upload validation row above).

## Deferred (cloud-dependent, carried to platform Phase 4 deploy smoke)

- **Azure Blob with real storage.** Azurite exercises the same `AzureBlobProfilePictureStorage` provider. A real storage account needs the Azure environment.
- **Redis L1 eviction across nodes.** Single-node invalidation is proven above. Multi-node needs two API instances behind one Redis, as in the deployed stamp.

## Smaller findings (not fixed here)

- Malformed JSON returns the framework's default ProblemDetails, without the `code` field, and echoes parser positions.
- 403 Forbidden returns an empty body instead of ProblemDetails.
- The stored blob path repeats the container name (`profile-images/profile-images/…`).
- The cache-invalidation log (`[Cache] BUMP …`) is Debug-level, so it is invisible at the container's Information level. Invalidation was proven from the database queries instead.
