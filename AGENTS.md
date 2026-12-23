# LlanSacco Agent Instructions

This file is the canonical source of truth and working contract for AI coding tools in this repository. If another tool-specific file conflicts with this one, this file wins and the other file should be updated.

## Start Every Coding Or Debugging Task

1. Read this `AGENTS.md` first.
2. Read `PLAN.md` and `PLAN_EXECUTION_STRATEGY.md` before phase or architecture work.
3. Read the closest relevant docs before changing code:
   - `docs/architecture/feature-folder-convention.md`
   - `docs/architecture/module-rollout.md` (enabling modules, and the roles and permissions that follow)
   - `docs/architecture/journal-controls-programme.md` (journal withdrawal, reversals, approval limits, branches)
   - `docs/architecture/persistence-standards.md`
   - `docs/architecture/saas-multitenancy-strategy.md`
   - `docs/architecture/ui-to-backend-flow.md`
   - `docs/development/environment-configuration-checklist.md`
   - `docs/development/local-platform.md`
   - `docs/development/azure-storage-configuration.md`
   - `docs/development/non-azure-deployment.md`
   - `docs/development/configuration-code-conventions.md`
4. Inspect the existing code before proposing or writing changes.
5. If a convention changes, update this file and the relevant docs in the same PR.

## Project Identity

- Repo: `LlanSys/LlanSacco`
- Product: LlanSacco
- Root namespace prefix: `LS`
- LlanSacco is the SACCO product, derived from BaseTemplate. Do not rerun template renaming on this established application.
- StarterTemplate is the default reference for platform and architecture work. Use BaseTemplate as a reference only when explicitly requested. Adopt proven StarterTemplate improvements selectively and preserve SACCO workflows, migration history, LS namespaces and application identities. Verify LlanSacco’s remediation gates independently.
- After protected data has been issued, `DataProtection:ApplicationName` is immutable without an explicit migration or security reset.
- Target framework: `.NET 10`
- Architecture: modular monolith with Clean Architecture boundaries and bounded-context feature folders.
- Current bounded contexts: `Accounting`, `Banking`, `CheckOff`, `ControlPlane`, `Cutover`, `HR`, `IAM`, `Loans`, `Membership`, and `Shared`. The machine-readable registry is `docs/architecture/bounded-contexts.json`.

## Architecture Rules

- Dependency direction is inward: `Domain <- Application <- Infrastructure/Persistence <- Api/UI`.
- `Domain` must not reference Application, Infrastructure, Persistence, API, or UI.
- `Application` must not reference Infrastructure or Persistence.
- `SharedKernel` must not reference Domain, Infrastructure, or Persistence.
- Infrastructure and Persistence implement contracts; they do not define business policy.
- Keep feature-owned code inside `Features/{Context}/{Feature}` in every layer where that code exists.
- Keep cross-cutting concerns outside feature folders: logging, middleware, generic caching, generic repositories, JSON helpers, base entities, and shared abstractions.

## Backend Conventions

- Use MediatR request/handler flows already established in the repo.
- Commands/queries and handlers should remain feature-owned.
- Each public top-level type normally occupies its own type-named file. The narrow default exception is a command slice: `CreateOrder.cs` contains `CreateOrderCommand` and its internal `CreateOrderCommandHandler`, and no unrelated types. Keep Command/Handler type suffixes; omit them from the paired file name. Separate command/handler files require an exact reviewed entry in docs/architecture/command-layout-exceptions.json. Validators always occupy separate type-named files, including internal validators: `Validators/CreateOrderCommandValidator.cs`. Do not bundle unrelated DTOs, settings, entities, or helpers. Partial generated companions retain their existing type-based naming.
- Use C# 12 Primary Constructors where applicable for classes, records, and struct declarations (e.g. controllers, handlers, services) instead of traditional constructor boilerplate.
- Use `Request` and `Response` suffixes for transport models instead of `Dto`. Do not mirror Domain enums to SharedKernel; use `string` properties in transport records and map them using `ToEnum()` at the boundaries.
- Use `AppResponse<T>` and existing `AppResponses`/`AppError` factories for expected business outcomes. Failure envelopes must contain a typed Error; Message alone is insufficient. Preserve the response contract and use the correct NotFound/Forbidden/Validation/BusinessRule semantics.
- Throw exceptions only for unexpected or exceptional failures.
- API responses must go through the established response/problem-details pattern.
- Problem `type` URIs and other wire identifiers name no product (`urn:problem:<code>`, never `urn:<initials>:`), because the rename script does not rewrite them; `ProductNeutralLiteralTests` enforces this.
- Do not leak exception type names, stack traces, provider errors, connection strings, or internal IDs into user-facing messages.
- All user-facing errors from the UI must be sanitized through the shared messaging pattern.
- Provider-specific integration DTOs belong beside the provider adapter. Shared contracts should stay provider-neutral and should not expose Stripe, M-Pesa, Azure, or other provider wire payloads.
- When a capability supports multiple runtime providers per operation, use a router/factory over isolated provider adapters. Do not make one provider adapter understand another provider's DTOs, credentials, or callbacks.
- Application-layer command/query handlers must use bounded-context Unit of Work interfaces (`ISharedUnitOfWork`, `IBankingUnitOfWork`, etc.) for persistence orchestration, not raw `IRepository<T>`. Stage writes and commit once with a `CancellationToken`: use `CompleteAsync(ct)` for the ordinary path, or let `ExecuteInTransactionAsync(operation, ct)` own its save/commit. Do not add a second save merely to satisfy this rule. Pass the request token to retry helpers, re-read mutable state inside every retry callback, and keep irreversible external side effects outside retries. Security work that must finish once started (sign-out and reuse or expiry revocation of refresh tokens) passes `CancellationToken.None` to the retry helper and to everything inside it, so a client disconnect cannot leave a user's tokens valid; `SecurityRevocationCancellationTests` covers it. For all-or-nothing retry flows involving embedded saves such as Identity, use an explicit shouldCommit predicate; a false result rolls back and clears tracked state. Omitted predicates retain intentional failure-result writes. Define domain-event semantics before selecting another transaction helper.
- Pass `CancellationToken` to all async I/O calls (`ReadAsStringAsync`, `CompleteAsync`, `SaveChangesAsync`, etc.) where the parameter is available.
- Strings: never compare by changing case. No `ToLower()`/`ToUpper()`, and no `ToLowerInvariant()`/`ToUpperInvariant()` just to compare. Pass `StringComparison.Ordinal`/`OrdinalIgnoreCase` to every `Equals`, `Contains`, `StartsWith`, `EndsWith`, `IndexOf` and `Replace`. Give dictionaries, sets and LINQ `Distinct`/`GroupBy`/`Contains` an explicit `StringComparer`. Sort for determinism with `StringComparer.Ordinal`. Use culture-aware comparison only for text a person reads. A C# `switch` on an already-normalized value is fine. `StringHandlingTests` fails the build on any `ToLower()`/`ToUpper()` in `src`.
- Machine keys have one stored form, trimmed lowercase invariant: module, permission, feature-flag and role-template keys, tenant identifiers, slugs, host names and route segments. Validators keep them ASCII (`[A-Za-z0-9._-]`), so lowercasing loses nothing; that is why lowercase, not the CA1308 uppercase advice, applies. Normalize in one helper or in the entity setter (`ModuleKeys.Normalize` for module keys, `TenantKeys` for tenant identifiers and host names), never at call sites. Customer references, department codes and account numbers are codes people read, not machine keys: they keep their upper-case form.
- SACCO role templates live in `RoleTemplateSeed`. Operators can also add and change templates (Control Panel → Modules); `RoleTemplateRules` holds them to the same rules. `PermissionKeys` come from the template's module and its dependencies; `OptionalPermissionKeys` come from other modules, never `control_plane.*`. No template may hold both halves of a separated duty, counting optional keys (`RoleTemplateSeedTests_PostgreSql`). When a permission is added, add it to the templates that need it, add its pair to `SeparatedDuties` if someone else must approve it, and raise the version of each changed template.
- ASP.NET Identity's uppercase `Normalized*` columns are owned by Identity: go through `UserManager`/`RoleManager`/`ILookupNormalizer` and never hand-roll that normalization.
- Database queries never call `ToLower()`/`ToUpper()` in a predicate (it defeats indexes). PostgreSQL compares text case-sensitively, so store the normalized form and compare normalized values for keys. Search text people typed with the repository's `WhereAnyContains` (`TextSearch` in `LS.Persistence.Common`: `ILIKE` on PostgreSQL, `LIKE` elsewhere, typed wildcards matched literally). Changing a stored form needs a migration that also merges rows that now collide.
- Format and parse persisted, logged and wire values with `CultureInfo.InvariantCulture`. Only text shown to a person uses the current culture. Show names, not keys.
- Always use `Guid.CreateVersion7()` instead of `Guid.NewGuid()` to ensure time-ordered identifiers.

## Persistence Rules

- Every declared `DbSet<T>` entity must have explicit EF configuration.
- Custom persistence context-related types use the project `DB` acronym, for example `IamDBContext`, `DBContextHelper`, and `ITenantFilteredDBContext`; keep Microsoft framework API names unchanged.
- Respect tenant isolation, soft delete, and audit actor conventions. Ordinary record removal uses soft delete. Preserve audited financial history and explicitly reviewed business lifecycles in the record lifecycle register. Update the policy and applicable guards together when introducing a new removal path.
- `CreatedBy`, `UpdatedBy`, `ActivatedBy`, `DeactivatedBy`, and `DeletedBy` must store stable actor identifiers, not display names or labels such as `DevelopmentSeed`.
- Every Unit of Work repository property uses a feature-specific interface and the `Repository` suffix, for example `IMemberTransactionRepository MemberTransactionRepository`. Entity repository interfaces inherit `IRepository<TEntity>`; never expose raw `IRepository<TEntity>` from a Unit of Work. Inject implementations; never construct generic repositories in property getters. Specialized non-entity/security contracts require a documented exception to inheritance, not naming.
- Prefer inherited generic repository methods unless a concrete repository method is persistence-specific. Use specifications for reusable query rules; do not invent aliases such as GetAllAsync/GetByIdAsync when ListAsync/FindByIdAsync already exist.
- Read-only generic methods are no-tracking. Mutations must use tracked retrieval or explicitly stage changes with UpdateAsync/UpdateRangeAsync before the Unit of Work commits; otherwise nothing is saved and no domain event is published. Architecture rule TRK001 catches this inside one method, but not when another method changes the entity it is given.
- Compose queries before materialization. Do not call `ToListAsync` before filters, tenant scope, paging, projection, or security scope are applied.
- Provider payment reports enter their workspace through `IWebhookWorkspace` before anything reads tenant data, and workers that read tenant data open one scope per Active tenant with `BackgroundExecutionContext.Initialize`; otherwise they run in the default workspace. Each workspace has its own PayBill (`Payments:Mpesa:Workspaces`). `PaymentRecord.ProviderReceipt` identifies the money and is unique across workspaces: match on it first, and leave `ProviderReference` (the STK checkout ID) unchanged.
- One payment submission asks the provider once. `BackendApiClient` repeats any request whose connection drops, so `PaymentCheckoutService` gives each submission an `IdempotencyKey` and `InitiatePaymentCommandHandler` answers a repeat from the saved payment, never as started when it failed or has no provider answer. HTTP clients that make a provider act must not retry POSTs, including through the default resilience handler (`PaymentInitiationTests_PostgreSql`). Once the payment is saved, the provider call and its result ignore the caller's cancellation.
- `PaymentStatus.Failed` means the provider refused or reported failure. When it may have acted but its answer was lost, a gateway returns `ErrorCodes.PaymentUnconfirmed` and the payment is `Unconfirmed`: not final, never failed by a timer, and settled by the provider's report. The STK callback address names the payment, so M-Pesa's report finds it without a checkout ID (`PaymentWorkspaceTests_PostgreSql`).
- Use `Any` for existence checks, not `Count > 0`.
- Use `CountAsync` only when the count is returned, logged, or used for a decision.
- Avoid N+1 query patterns. Batch identifiers and map results in memory.
- Cursor pagination must fetch `pageSize + 1` before trimming.
- **LlanSacco uses PostgreSQL as its only database provider.** SQL Server support has been removed. Each bounded context has one migration chain generated with its `*PostgreSqlDBContext`. When adding EF Core migrations, always specify the context's existing PostgreSQL migration folder (the folder containing its `*PostgreSqlDBContextModelSnapshot.cs`), for example `dotnet ef migrations add <Name> --project src/Backend/Persistence/LS.Persistence/LS.Persistence.csproj --startup-project src/Backend/Api/LS.Api/LS.Api.csproj --context IamPostgreSqlDBContext --output-dir Migrations/IamPostgreSqlDB`. Do not rely on default output directories. See `docs/development/database-migrations.md`.
- **Database Context Factories:** When creating `IDesignTimeDbContextFactory<T>` implementations, always specify a provider-specific fallback connection string using `DesignTimeConfigurationFactory.GetConnectionString(..., fallbackConnectionName: "DefaultPostgreSqlConnection")` to prevent parsing crashes from incompatible connection string parameters.
- **Idempotent Migrations:** EF Core index creations are globally intercepted by the custom SQL generator `IdempotentNpgsqlMigrationsSqlGenerator` to inject `IF NOT EXISTS` logic. Do not write manual raw SQL for idempotency on index creation—the generator handles this automatically. Do not set `DatabaseSettings:Provider`; the API refuses to start if it is set to anything other than `PostgreSql`.
- Every bounded-context DbContext with migrations is listed in `ops/migrations/contexts.txt`. Deployment workflows build and run one bundle per listed context through `scripts/migration-bundles.sh`; architecture guardrails fail when a PostgreSQL context is missing from the list or has pending model changes.
- A bounded context references another context's aggregates by identity only (for example `MemberId`). Do not add navigation properties to another context's entities: EF would create duplicate copies of that context's tables in your migrations.
- PostgreSQL does not fill a `bytea` row version, so the application writes it. Every context calls `DBContextHelper.StampPostgreSqlConcurrency(this)` in `SaveChangesAsync`, after `UpdateAuditAndSoftDelete`, and its `RowVersion` properties are `ValueGenerated.Never`, set by `ApplyStandardModelConventions` or, in the Control Plane, `ConfigurePostgreSqlConcurrency`. Without `Never`, EF ignores the stamped value. The empty column default only lets a row be inserted; it does not detect conflicts (`MigrationCoverageGuardrailTests`, `RowVersionConcurrencyTests_PostgreSql`). `ExecuteUpdateAsync` bypasses the stamp, so set `RowVersion` in it whenever tracked saves can touch the same row.
- A save that loses a race throws `DbUpdateConcurrencyException`. The API answers 409 with a reload message, so catch it only to retry or to say something more specific, and never reuse a duplicate-value message for it. After catching it, detach the failed entries or clear the tracker before the same context saves again. The row version covers the time between a handler's read and its save, not how long a form was open.

## Validation, Logging, And Caching

- Add FluentValidation validators for write requests that can accept user input. Keep each validator in a separate type-named file under its feature and prove it is discovered by DI and runs through MediatR. Application DI scans internal validators explicitly. Verify registration and validation through MediatR.
- Use source-generated `LoggerMessage` methods; do not add free-form logging in new code paths.
- Every `catch` block must log or deliberately translate the error into an expected result.
- Every query needs an explicit policy through the existing cache contracts. Use IUncachedQuery with a reason for always-fresh or sensitive reads. Cached reads use ICachableRequest with an explicit scope, discriminator and TTL. Every command implements exactly one marker: `ICacheInvalidatorRequest` with the actual invalidation keys, or `INoCacheInvalidation` when no cached read depends on its data (add a short comment beside the marker when the reason is not obvious). There is no central register; architecture rule CACHE002 enforces it. Invalidation follows successful commit. Failed results stay out of the cache. Verify behaviour ordering, tenant/user impact, and non-MediatR writers.
- Keep cache keys tenant-aware where data is tenant-scoped.
- `Tenant.CustomerReference` is a vendor-owned label that matches one customer across separate products. Every customer workspace has one (`CustomerReferenceFormat`, numbered from the `CustomerNumbers` sequence for new customers, product code `LS02` from `ProductIdentity`); the platform host workspace (`Tenant.PlatformTenantId`) has none. It is not unique and never resolves a tenant or grants authority; keep it out of tenant-facing and public responses.

## IAM And Security

- IAM is a core platform capability, not an application-specific feature.
- Administrative endpoints require permission-based authorization, not only `[Authorize]`. For member self-service routes, use the exact member self-service policy and resolve ownership from the authenticated IAM actor and active membership in the current tenant. The route policy alone does not establish record ownership.
- Admin MFA enforcement is intentional; non-admin MFA can be policy-driven.
- Session lifecycle must expire cleanly, warn before timeout, and avoid stale UI state.
- Blazor tokens use protected browser storage with a circuit-scoped in-memory fallback; do not mirror bearer or refresh tokens into Redis.
- Passkeys come only from the `Passkeys` settings (no hard-coded domain or origins); with passkeys enabled, `ServerDomain` and `Origins` are required at start-up. Each passkey records its relying-party domain (`Passkeys:ServerDomain` at registration); users remove only their own, by audited soft delete.
- Every deployment file that configures the API sets `Passkeys__ServerDomain` (the web app's host) and `Passkeys__Origins__0` (its HTTPS origin), because the API refuses to start without them (`PasskeyDeploymentTests`). Changing `Passkeys:ServerDomain` stops passkeys registered for the old domain from working.
- Anonymous passkey sign-in must not tell a caller whether an account exists. Sign-in options take no user name, read no account and list no passkeys, so registration requires a discoverable passkey. The sign-in step looks up the passkey before the typed name and gives one message for every refused passkey.
- Passkey registration and sign-in require user verification (a PIN or biometrics), an active account with a confirmed email, and the persisted uniqueness and ownership checks in `PasskeyCredentialPolicy`. Challenges are tenant-scoped `PasskeyChallenge` rows that last five minutes and work once: spend them with the repository's atomic conditional update, outside the sign-in transaction, so failed and unreadable attempts spend them too. Do not replace this with a cache read and remove.
- External sign-in (Microsoft, Google) goes through `ExternalSignInController`: the workspace is resolved first and carried in protected OIDC state, the return URL must be `/iam/sso-callback` on that workspace's UI address or an `ExternalSignIn:ClientOrigins` entry, and the identity key is `SHA256(issuer + "\n" + sub)`. Accounts are reached only by a linked login: an activation link accepted with a proven email (Google `email_verified`, Microsoft `xms_edov`) or Connect from the Security page. Never link or create accounts by email. Exchange codes and connection tickets are single-use and hashed (`SsoCodeStore`); redeeming a code gives two-factor accounts the normal 2FA challenge.
- Workspaces bind the Microsoft directories (`tid`) and Google domains (`hd`) their staff come from (`WorkspaceSignInBinding`; one active binding per directory across all workspaces). A binding comes only from a signed token after a workspace administrator's single-use link (`sign_in.manage`, MFA-enrolled); Microsoft admin consent is only an expectation. Directories are invitation-only: never create accounts from a sign-in. `ExternalSignIn:RequireDirectoryBinding` (default `true`) enforces bindings on sign-in and Connect. Microsoft sign-in is one multi-tenant app (`organizations/v2.0`); each token's issuer must match its own `tid`, and Microsoft identities are keyed by `tid` + `oid`. See `docs/architecture/multi-tenant-external-sign-in.md`.
- A second factor never stands alone. When a password or external sign-in owes a second factor, `SignInChallengeFactory` issues a 5-minute challenge token (`temp_auth`, `tenant_id`, `credential_stamp` = hash of the security stamp) and no session. Authenticator (`totp/verify`) and emailed `Login` codes complete a sign-in only with a valid challenge for the same user; a changed security stamp or expired token fails. Finishing authenticator setup instead needs the user's own signed-in session. The public `email-otp/send` endpoint sends only `Login` codes, and only with the challenge; password-reset codes come from forgot-password (`FromServerFlow`). Challenge tokens carry their own audience (`<Audience>/sign-in-challenge`), so they are never accepted as access tokens; read them only through `IJwtService.GetPrincipalFromTempToken`. The Blazor client keeps the challenge in circuit memory only (`AuthSession`), never in storage or the URL.
- Profile images are private assets. Use API-mediated access, not direct public blob URLs.
- Local secrets belong in `dotnet user-secrets`; production secrets belong in Azure Key Vault/App Service configuration.
- Never commit secrets, connection strings, app passwords, tokens, private keys, or local temp files.

## Frontend Conventions

- Blazor UI talks to the backend API boundary for app flows.
- Use MudBlazor components where practical and keep UI compact, responsive, and consistent.
- Use `wwwroot/css` for app CSS.
- Avoid JavaScript unless Blazor cannot access the browser capability directly.
- Errors that escape a page are caught by `PageErrorBoundary` in `MainLayout`; add new failure kinds to `PageErrorMessages` instead of showing exception text. See `docs/architecture/ui-to-backend-flow.md`.
- Tables should support compact layout, horizontal overflow, pagination/search/filter patterns, and consistent actions. Listing tables use the Identity & Access style: a `list-toolbar` search row, the table inside `bt-table-scroll bt-table-nowrap` (dense, `Breakpoint.None`), `StatusChip` for statuses, `TableRowActions` for the Actions column, and `ListTablePager` (or `GlobalTablePager` for server paging) for the "Showing x–y of z records" footer. Only the rows scroll: `bt-table-scroll` keeps the header and footer in place, so every list table uses it with `FixedHeader="true"`. Table, dialog and pop-up headers are shaded globally in `app.css` (`--bt-header-surface`); do not restyle them per page.
- `CustomAuthenticationStateProvider` republishes every `IAuthSession.AuthenticationChanged`, so protected pages see sign-in and sign-out without a reload. Background session checks drop the user only when the API rejects the session, never because it was unreachable or failed (`SessionFailures`). `SessionIdentityTests` guards both.
- Buttons by role: add/create actions that open a form or dialog (New Product, Onboard Member, Create role) and a page's main action (Manage Products) are solid, `Variant.Filled` `Color.Primary`, with an icon; links to another view (View All Members) are `Variant.Outlined`; actions that commit data (Save, Create/Update in a dialog, Submit, Copy Link) are `Variant.Filled` `Color.Success`; Cancel and Close are always the shared `CancelButton` (outlined with a cross); other secondary actions are `Variant.Text`; destructive actions use `Color.Error`. The session timeout and other shared chrome take colours from the theme palette (`--mud-palette-*`), never hard-coded hues.
- Listing pages follow the Customer hierarchy: create actions occupy a separate top-right page action row, shown-count badges occupy the list heading's right edge, and search/filter controls occupy a full-width row below the heading.
- Module dashboards show `DashboardTile` figures over `MonthlyChartCard`/`BreakdownCard` charts, with icon buttons at top right leading to the lists (the main one solid, the rest outlined) and no Quick Actions card. No two buttons do the same job, and every figure comes from recorded data, never a placeholder. Show money with `ToKes()`, never the "C" format.
- New route guards must use native Blazor authorization: `@attribute [Authorize]`, `@layout` with a policy-protected layout, or `<AuthorizeView>`. Do not add new ad-hoc `HasPermission()` checks for route-level gating; leave existing `HasPermission()` calls for inline UI visibility unchanged.
- Control Plane pages must use `ControlPlaneLayout` (`@layout ControlPlaneLayout`), which enforces the `ControlPlane.Access` policy at the layout level before `OnInitializedAsync` fires. Guard each page and action with the specific `PlatformPermissions` constant (`LS.SharedKernel.Features.ControlPlane`), never a coarse permission.
- Platform permissions are honoured only when granted directly to a host-tenant user on an MFA-enrolled session. They are never assigned to roles; they are direct grants to host-tenant staff. No role passes a permission check by name: administrators hold workspace permissions as claims through Tenant Administrator, so never add a role check in place of a permission. SACCO business screens (products, dividends, loans) use tenant permissions, never platform ones.

## Source Formatting

- Four spaces, Allman braces, one statement per line, block-bodied procedural methods and a soft 120-column target. Format focused scopes with `scripts/Format-Code.ps1 -Include <paths>`; never reformat migrations or generated files.
- One public top-level type per file, named after the type (architecture rule LAY002).

## Platform And Tenant Boundaries

- Platform staff are host-tenant users holding direct `control_plane.*` grants. Manage them only through `/api/v1/control-plane/staff`: operators grant or revoke only permissions they hold, never change their own access, and must leave another active MFA-enrolled staff administrator. Every change is audited in `PlatformStaffChanges`.
- Users, roles and their memberships are tenant-owned. Every tenant DbContext enforces tenant ownership on writes, and IAM rejects identity rows that reference another tenant's user or role. Work for another tenant runs in that tenant's own scope (`BackgroundExecutionContext`), never by writing across tenants.
- Authority is re-read on every request (`LiveAuthorityMiddleware`); never rely on token claims for roles, permissions, MFA or password-change state.
- Feature code uses only its own context's units of work, repositories and persistence (`ContextDependencyTests.Feature_Workflows_Use_Their_Own_Context_Persistence`). To read or change another context's data, call a contract that context owns under `Features/{Owner}/.../Contracts/Interfaces` (for example Banking `IMemberFundsQueries`, Membership `IMemberDirectory`, HR `IEmployeeAccountDirectory` and `IDepartmentDirectory`, Shared `IEmailTemplateProvider`), or an integration contract. The test's allowlists are for reviewed platform workflows only; never add a product feature to them, and never grow `docs/architecture/architecture-debt.json` (CI rejects it). IAM stays independent of product features (`Iam_Does_Not_Depend_On_Product_Features`, skipped until plan decision D3 in #101 removes IAM's HR dependency). Rules name dependencies as whole namespaces without a trailing dot: NetArchTest matches a dotted prefix to nothing, so `FindNamespaceViolations` rejects one, and each rule has a `BoundaryProbe` test that proves it catches a violation.
- New ledger postings: the context that owns the money movement builds the entries and publishes `JournalPostingRequestedIntegrationEvent` in its own commit (see `SavingsJournals`). Do not add Accounting consumers for another context's events, so Accounting stays free of SACCO rules.
- Journals entered by staff (`CreateJournalCommand`) wait as `PendingApproval` until someone other than the preparer approves them (`transactions.approve`), and the year lock is checked again at approval. Only system postings call `ILedgerService.PostJournalAsync` directly. Ledger balances count `Posted` journals only, and a year cannot be locked while journals dated in it await approval. A review changes the status only while the journal is still pending (`IJournalRepository.TryReviewAsync`), so concurrent reviewers cannot both succeed. Its preparer, and nobody else, can withdraw it with a reason while it is pending (`IJournalRepository.TryWithdrawAsync`, the same condition); a withdrawal never fills the review columns. A rejected or withdrawn journal keeps its reference; its correction has a new reference and names it in `SupersedesJournalId` (at most one correction each). A posted journal is never edited: one that staff entered is cancelled by a linked reversal (`ILedgerService.SubmitReversalAsync`, `transactions.reverse`, `ReversalOfJournalId`), which waits for approval like any journal while the original stays `Posted`. A system posting is reversed only by the area that sent it, which `Journal.SourceModule` records, so every sender passes its module key in `JournalPostingRequestedIntegrationEvent`. Preparers follow their journals at `/accounting/journals/mine` (menu: My Submitted Journals, `transactions.create`); approvers work at `/accounting/journals/pending` (menu: Journal Approvals, `transactions.approve` or `transactions.approve.senior`).
- Journal approval limits: `JournalApprovalPolicyVersion` holds each workspace's bands by amount and is never edited; a change adds a version (`/accounting/approval-policy`, `journal-approval-policy.manage`). `LedgerService` copies the number of approvals and senior approvals onto the journal when it is submitted, so a policy change never affects a waiting journal. `ApproveJournalCommand` holds the journal's row (`IJournalRepository.HoldForApprovalAsync`), records a `JournalApproval`, and posts only when both counts are met. Every rule about who may approve or reject lives in `JournalReviewer`, which the approvals page also uses to decide what to offer. A senior approval comes from `transactions.approve.senior` or an `ApproverCeiling` covering the amount, and a ceiling never counts in the top band. "Entered by staff and approved" means the journal has a `JournalApproval`, not `ReviewedBy`. Contexts other than IAM ask what a user may do through `IActorPermissions` (Shared), which reads live authority; Accounting never references IAM.
- LlanSacco's modules are listed in `DeployedModuleManifest` (code) and `ModuleDefinitionSeed` (dependencies). Add every new page to `DeployedModuleManifest.Pages` (its module, `ModulePageTests`) and to `PageAccess` (the permissions that load its data, `PageAccessTests`), and put `[RequirePageAccess("/route")]` on it; menus follow the same rule. Give a new permission context its module in `PermissionSeed.OwnerModule`, and give a page with a new kind of path its module in `ModuleCatalogueSeed.PageModule`. A product feature may use another only if its module declares that dependency (`ContextDependencyTests.Product_Modules_Depend_Only_On_The_Modules_They_Declare`). Modules are enforced: `PermissionAuthorizationHandler` needs the permission and its module (`IEffectiveModulePolicy`), and `ModuleAvailabilityMiddleware` refuses signed-in requests to a controller whose `[RequireModule("key")]` module is off. Put `[RequireModule]` on every controller of an optional module (`ApiAuthorizationTests`) and on an action elsewhere that serves one, such as giving an employee access; list what stops with each module in `ModuleSwitchOffTests_PostgreSql`; ask only for permissions of that module or its dependencies (`ModuleSeedTests_PostgreSql`), and put `[RequireModuleAccess("key")]` on a page that needs no permission. A page or dialog that loads another module's data first checks that the user holds its permission. Every workspace has the essential modules `core` and `iam` (`ModuleDefinition.EssentialKeys`). Every permission in `[RequirePermission]` must be seeded in `PermissionSeed`, because administrators hold permissions as claims; `WorkspaceAdministratorAccessWorker` gives a new one to the Tenant Administrator roles within five minutes of an upgrade. Job roles come only from role templates (`RoleTemplateSeed`, or one an operator adds under Control Panel → Modules): never create one in code. Workspace roles change only through `IWorkspaceAdministratorAccess` and the IAM role screens. See `docs/architecture/module-rollout.md` and `docs/architecture/module-system-adoption-plan.md`.
- Every workspace reads its menus, permissions and permission and menu choices from the module catalogue, plus what it added itself: use `IEffectiveNavigation`, `WorkspacePermissions` and `IWorkspaceReferenceData`, never the `MenuItems`, `Permissions` or reference tables alone, whose built-in rows exist only in the first workspace. Changes to a built-in menu are stored in `NavigationOverrides`. A change to `MenuItemSeed` or `PermissionSeed` needs an IAM migration and a control-plane migration, because the catalogue is derived from them.
- Branches belong to the Shared context (`Features/Shared/Branches`); every other context reads them only through `IBranchDirectory` (`ContextDependencyTests.Branch_Data_Is_Reached_Only_Through_The_Branch_Directory`). Each workspace has exactly one head office (`BranchesSetup` creates `HQ`), which cannot be deactivated; branches are retired by deactivation, never deleted. Staff are linked by IAM user ID (`StaffBranchAssignment`, soft-deleted, every change in `StaffBranchAssignmentChanges`), and nobody changes their own assignments. Journal lines may name only an active branch of the workspace: checked on submit, on posting and again at approval. A handler that loses a race on a unique index or row version answers Conflict through `IWriteConflicts`. See `docs/architecture/journal-controls-programme.md`.
- Demo data may be fictional; workflows, postings, approvals and calculations must follow real SACCO practice. People in seeds, migrations, scripts, tests and docs must be made up: no real names, ID numbers, phone numbers or email addresses. Use a reserved domain such as `jamii.example` (`SeededStaffTests`). EF copies seed data into every migration Designer file, so a real detail is hard to take back. See `docs/development/demo-sacco.md`, which also lists what to remove before real SACCOs.
- Starting data for a workspace: implement `IWorkspaceSetup` in the owning feature. `WorkspaceSetupJob` runs it for every active workspace every five minutes, so it must be repeatable and leave existing data alone. Seeds (`HasData`) reach only the first workspace. Ledger accounts are supplied with `IStartingAccounts` instead: Accounting holds only those any organization needs, and never depends on the features that use it; what postings can be mapped to is likewise supplied with `ILedgerSubjects`.
- Accounts are admitted per workspace by `TenantUserStore`: usernames and emails are unique within a workspace, and staff accounts (no `MemberId`) are limited by the tenant's `MaxUsers` (0 = no limit). Never create users outside `UserManager`.
- Access is delegated, never escalated: `IamDelegation` requires the actor to hold every permission they grant or remove (directly or through a role), `users.manage_roles` for role changes, and never allows platform keys. System Administrator and Tenant Administrator (`RoleAccessRules.IsProtectedRole`) can't be assigned, removed, renamed, deleted or given other permissions through IAM edits. A workspace's administrators hold Tenant Administrator; System Administrator is only the bootstrap role and has no holders.
- The Member role is for members, not staff: it never holds permissions and can't be renamed or deleted (`IamDelegation.IsMemberRole`). Every path that changes a role's permissions must refuse it. Member actions use `[MemberSelfService]`, find the member through `ICurrentMemberResolver`, never trust a member id from the request, and need a test that another member's records are refused.
- A tenant's first administrator is invited through the control plane (`administrator-invitations`), receiving that tenant's own Tenant Administrator role and a one-time link on the tenant's UI address.

## Company Frontend Routing

- A tenant's own UI address (`DedicatedFrontendOrigin`) is canonical, unique and bound to that tenant; shared UIs are listed in `Tenant:CentralFrontendOrigins`. The UI resolves its workspace from its own address before restoring a session and sends `X-Frontend-Origin` on every call. Unknown or mismatched origins fail closed and never fall back to the default tenant.
- Links in emails for a tenant with its own UI address are built on that address.

## Azure And Configuration

- Every settings POCO must have a matching JSON/config section.
- Parse configurable modes, providers, transports, and strategies once into typed values, then use `switch` branches with fail-fast unsupported-value errors.
- Keep technical configuration enums in the owning layer; reserve Domain enums for business language and invariants.
- Prefer Azure managed identity in deployed Azure environments.
- GitHub Actions authenticates to Azure through OIDC workload identity federation; do not add publish profiles or long-lived Azure client secrets to deployment workflows.
- Use connection strings only for local development or controlled non-managed-identity scenarios.
- Key Vault secret names use double hyphen mapping, for example `Section--Setting`.
- Environment variables use double underscore mapping, for example `Section__Setting`.
- Production email delivery must use approved provider API adapters. Personal mailbox SMTP is not a production path; Mailpit SMTP is local-only capture infrastructure.
- Keep Azure setup notes in `docs/development/azure-storage-configuration.md` and the checklist in `docs/development/environment-configuration-checklist.md`.
- Run application hosts from Visual Studio and local infrastructure through `ops/local/docker-compose.yml`; do not replace or remove Azure production provider configuration when adding local providers.

## Workflow Rules

- Set NuGet package versions in `Directory.Packages.props`. Keep package references versionless and restore through the repository's NuGet.org-only configuration.
- Keep MassTransit on the approved Apache-2.0 8.x exact shared pin, as StarterTemplate does. MassTransit v9 is commercially licensed and refuses to start without a licence key. Each context stages messages through its own `EntityFrameworkScopedBusContext` (`ContextEventPublisher`).
- The API validates every service registration at startup in all environments. `Baseline / Startup` in CI starts the real API with RabbitMQ messaging and background jobs enabled (`scripts/test-app-startup.ps1`); keep it passing.
- Run `./scripts/Format-Code.ps1 -Include <changed path>` for C# and Razor formatting, or add `-Check` to verify the result. See [package management and formatting](docs/development/package-management-and-formatting.md) for the workflow.

- Preserve user changes. Do not revert unrelated work.
- Never edit a test just to turn a failing run green: no loosened assertions, changed expected values, skips, deletions or retries. A failing test is evidence. Find out why it fails, then fix the code or the environment it runs in. Change a test only when the behaviour it checks is wrong or has deliberately changed, and say so in the PR.
- Use the main LlanSacco checkout for phase work. Switch branches in that checkout and keep local Compose configuration in place.
- Architecture debt is recorded exactly in `docs/architecture/architecture-debt.json`, with rule, file, symbol, evidence, and owning remediation phase. CI rejects new violations and stale entries. Never regenerate or expand the register to hide a regression; remove resolved entries in the fixing PR. See `docs/architecture/architecture-guardrails.md`.
- Prefer small, focused commits with clear messages.
- When adding or modifying constructor dependencies for core abstractions (like `DbContext`), ensure the dependency injection configurations in the integration tests are also updated to provide those services.
- Before opening or updating a PR, run:
  - `dotnet build src\Backend\Api\LS.Api\LS.Api.csproj --no-restore -p:UseSharedCompilation=false`
  - `dotnet test tests\LS.Tests.Architecture\LS.Tests.Architecture.csproj --no-restore -p:UseSharedCompilation=false`
- During remediation, deployment and provisioning are manual-only and require `LLANSACCO_DEPLOYMENT_ENABLED=true`. Publishing images requires manual dispatch plus `LLANSACCO_PUBLISH_ENABLED=true`. Keep these disabled until LlanSacco targets and credentials are verified. Import and remediation changes use PRs to `main`; `Required / Remediation` must pass before merge.
- PRs should explain what changed, why, impact, and checks.
- If a review comment is valid and small, update the same PR branch.
- If a review comment changes scope materially, discuss before expanding the PR.

## Tool-Specific Entry Files

The following files exist only to point other AI tools back to this canonical file:

- `.github/copilot-instructions.md`
- `CLAUDE.md`
- `GEMINI.md`
- `.cursor/rules/llan-sacco.mdc`
- `.windsurfrules`

Keep these files short and aligned with this file. Do not let them become independent rulebooks.

## Local application isolation

- Each application host must have its own UserSecretsId; clones must regenerate identities and allocate distinct host ports and Compose project/volume names.
- LlanSacco's local web app runs on its own `llansacco.localhost` host (`APP_WEB_HOST`), so its passkeys and cookies stay separate from other local applications; the API stays on plain `localhost`. Local tenant UI addresses go under that host (`company.llansacco.localhost`). See docs/development/local-platform.md.
- Run scripts/check-local-endpoints.ps1 before starting local infrastructure; supply new Compose files explicitly. See docs/development/local-platform.md.
