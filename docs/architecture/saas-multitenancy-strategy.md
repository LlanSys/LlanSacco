# SaaS Multitenancy Strategy

This document defines how LlanSacco should model SaaS tenancy, deployment isolation, and environment configuration before cloning the template for client products.

## Decision

LlanSacco uses a hybrid deployment-stamp SaaS model.

- A tenant is a customer organization, business unit, or client workspace served by a product built from LlanSacco.
- A deployment stamp is an isolated runtime and resource boundary. A stamp can host one tenant or a controlled pool of tenants.
- The same Docker image and codebase can be deployed many times with different stamp-scoped configuration.
- Resource groups, Key Vaults, databases, storage accounts, caches, and messaging resources are provisioned by infrastructure code, not by copying portal settings manually.

This gives us a low-cost pooled path for early tenants and an isolated premium/compliance path for clients that need stronger separation.

## Supported Isolation Tiers

| Tier | Compute | Database | Key Vault | Storage | Cache and messaging | Use case |
| --- | --- | --- | --- | --- | --- | --- |
| Local development | Visual Studio app hosts plus Docker infrastructure | PostgreSQL 17 container | User-secrets and local key ring | Local filesystem or Azurite | Redis, RabbitMQ, Mailpit, Azurite containers | Development and demos |
| Pooled production stamp | Shared container app or app service for a tenant pool | Shared database with tenant filters | Stamp Key Vault | Stamp storage account | Stamp Redis and Service Bus/RabbitMQ | Low-cost tenants with acceptable logical isolation |
| Isolated tenant stamp | Tenant-specific container app or app service | Tenant database or isolated elastic-pool database | Tenant or stamp Key Vault | Tenant or stamp storage account | Tenant or stamp cache and broker | Regulated, premium, noisy-neighbor-sensitive, or custom clients |

Pooled stamps are allowed only when tenant isolation is enforced at the data layer and covered by tests. Isolated stamps are preferred when a client needs physical isolation, custom resources, region-specific hosting, or stricter compliance boundaries.

## Control Plane And Data Plane

LlanSacco should separate SaaS control-plane concerns from product data-plane concerns.

The control plane owns tenant and deployment metadata:

- Tenant ID, display name, hostnames, status, and isolation tier.
- Customer reference: the vendor's own number for the customer (one per legal entity). Enter the same reference on that customer's workspaces in every product to match records and invoices. Every customer workspace has one: it is generated for a new customer, or entered for a customer who already uses another product. It reads as product, year joined, number and check digits (`LS02-26-00042-92`): the product is the one the customer first joined, written as its product code: the namespace prefix and a two-digit number from the [product list](../development/product-codes.md) that is never reused. The number comes from a database sequence and is never reused. The same customer keeps its reference in other products, so it may repeat within a product, and never grants access. Only platform staff see or edit it. The platform host workspace has none.
- Deployment stamp ID and target resource group.
- Database provider and connection resolution strategy.
- Key Vault URI and storage/cache/messaging provider choices.
- Feature flags, enabled integrations, and optional add-ons.

The data plane serves normal product traffic:

- Resolves the current tenant from hostname, authenticated claims, or an approved tenant resolver.
- Applies tenant filters and authorization to business data.
- Reads only the stamp-scoped configuration injected into the host.
- Does not know about unrelated tenant resource groups, Key Vaults, or databases.

## Configuration Rules

The application code reads stable configuration sections. The deployment stamp supplies the values.

- Code reads normal .NET keys such as `ConnectionStrings:DefaultConnection`, `CacheSettings:Provider`, and `ProfileImageStorage:Provider`.
- Local development uses `dotnet user-secrets`.
- Azure App Service and Azure Container Apps use environment variables and Key Vault references.
- Key Vault secret names use double hyphen mapping, for example `CacheSettings--Azure--ConnectionString`.
- Environment variables use double underscore mapping, for example `CacheSettings__Azure__ConnectionString`.
- Each isolated stamp can reuse simple secret names because the Key Vault itself is isolated.
- Avoid one shared Key Vault with tenant-prefixed secrets unless we deliberately choose a shared-compute model and have tests proving tenant secret routing cannot cross boundaries.
- Managed identity access must be scoped to the stamp resources the app is allowed to read.

For Azure Container Apps, Bicep or Terraform should inject the stamp-specific environment variables and secret references. The container image must not contain secrets.

## Infrastructure As Code Rules

Do not manually copy resource groups in the portal. Define reusable infrastructure modules and parameter files.

Core modules should cover:

- Resource group or stamp boundary.
- Container registry selection: GHCR, ACR, or another approved registry.
- Container Apps environment or App Service plan.
- API and UI container apps or web apps.
- Managed identities and role assignments.
- Key Vault.
- PostgreSQL (Azure Database for PostgreSQL Flexible Server in Azure); it is the only supported database provider. Tenants/stamps keep a `DatabaseProvider` field, but `PostgreSql` is its only supported value.
- Storage account and private containers.
- Redis.
- Service Bus or selected broker.
- Application Insights or approved observability sink.

Optional add-on modules should be conditional, for example AI Search, extra storage, per-tenant broker, or a different database provider for a specific client.

## Stamp Authentication Policy

- **Pooled stamps** stay single-app, meaning the Control Plane and Data Plane share the same overarching identity provider configuration (e.g., a shared Entra ID app registration).
- **Isolated and regulated stamps** MUST get a separate ControlPlane auth realm. This requires a distinct Entra ID app registration (or equivalent IdP configuration) per isolated stamp, with a distinct JWT audience.
- Platform staff must structurally never receive a `tenant_id` claim within the isolated realm, ensuring complete structural isolation of identity and preventing token reuse across boundaries.

## Database Strategy

LlanSacco currently supports the pooled-database model through tenant-scoped entities and global query filters.

Before marking database-per-tenant or PostgreSQL support as production-certified, we must add:

- A tenant catalog and connection resolver.
- Provider-specific EF Core registration.
- Provider-specific migration bundle strategy.
- Automated tests for tenant isolation and migration execution.
- Operational runbooks for backup, restore, and tenant movement.

Do not claim a provider is supported just because infrastructure can provision it. The code, migrations, tests, and deployment workflow must be certified together.

## Deployment Flows

The intended container flow is:

```text
Visual Studio -> GitHub Repo -> GitHub Actions -> Docker image -> GHCR or ACR -> Azure Container Apps
```

The same image can be deployed to multiple stamps:

```text
LlanSacco API image:v1.2.0 -> aca-tenant-a with Tenant A configuration
LlanSacco API image:v1.2.0 -> aca-tenant-b with Tenant B configuration
LlanSacco API image:v1.2.0 -> aca-custom-client with custom provider configuration
```

The registry and deployment target are CI/CD decisions. Runtime provider behavior is configuration. Product behavior is feature flags. Keep these concerns separate.

## Blazor And API Boundary

Blazor remains an API client in this template. It must not own database credentials, Key Vault access, or tenant data isolation policy.

Real-time dashboards should use API-authorized SignalR channels and tenant-aware groups. Do not make dashboard refreshes bypass the API or tenant policy.

## Readiness Gate

SaaS multitenancy is ready when:

- The current tenant can be resolved consistently.
- Tenant-scoped data cannot leak across tenants.
- Stamp-scoped configuration is documented and tested.
- IaC can provision at least one pooled stamp and one isolated stamp shape.
- CI/CD can deploy the same image with different stamp configuration.
- Key Vault, storage, cache, messaging, and database settings are aligned with the selected stamp.

---

## Middleware Ordering And Tenant Resolution Contract

This section documents a deliberate architectural decision. **Do not change the middleware order without updating this section.**

`TenantResolutionMiddleware` is placed in the pipeline **after `UseRouting()`** and **before `UseAuthentication()`**:

```
UseRouting()
UseMiddleware<TenantResolutionMiddleware>()   ← hostname-based resolution runs here
UseAuthentication()                            ← JWT tenant_id claim is available from here
UseAuthorization()
```

**Ingress rules (enforced, aligned with StarterTemplate):**
- A tenant selector header (`X-Tenant-Id`) must be exactly one non-empty GUID, otherwise 400.
- A request to a host not listed in `Tenant:CentralApiHosts` must match exactly one Active tenant host name on this stamp (`Tenant:DeploymentStampId` when set), otherwise 404. A selector that names a different tenant is a 400.
- On a central API host a selector must name an Active tenant on this stamp, otherwise 404.
- After authentication, `TenantClaimBoundaryMiddleware` returns 403 when the token's `tenant_id` differs from the resolved tenant, or (with `DeploymentStampId` set) when the token's tenant is not Active on this stamp.
- `Tenant:CentralApiHosts` must list the public API DNS name and the internal name the UI calls (Azure modules set `Tenant__CentralApiHosts__0`; local development uses `localhost`, `127.0.0.1`, `::1`, `api`). An unlisted API host returns 404 for every request.
- **Payment provider reports.** Providers send no workspace selector, so on a central API host a report would run in the default tenant. M-Pesa callback addresses end in the workspace ID; Stripe events carry it in the signed session metadata. Both go through `IWebhookWorkspace`, which accepts only an Active tenant on this stamp that does not conflict with the request's host. The ID is routing, not proof: M-Pesa callbacks are unsigned. Each workspace has its own PayBill (`Payments:Mpesa:Workspaces`).
- **Background work.** A worker that reads tenant data lists the Active tenants on its stamp and opens one scope per tenant with `BackgroundExecutionContext.Initialize`. A scope without it silently runs in `Tenant:DefaultTenantId`.
- **Frontend routing.** The Blazor UI sends its own browser origin as `X-Frontend-Origin` on every call. An origin equal to a tenant's `DedicatedFrontendOrigin` binds the request to that tenant (it must be Active on this stamp, otherwise 404; a conflicting selector is a 400). An origin listed in `Tenant:CentralFrontendOrigins` is a shared UI and binds nothing. Any other or malformed origin is refused (404 or 400). Before anything else the UI calls `GET /api/v1/workspaces/resolve`; an unknown address shows "Organization Address Unavailable" instead of falling back to the default tenant.
- Set a tenant's dedicated UI address with `PUT /api/v1/control-plane/tenants/{id}/frontend-address` (`control_plane.edit_tenants`). Addresses are canonical https origins (http only for loopback and `*.localhost`), unique across tenants, and never a central origin. Each deployment must list its shared UI origins in `Tenant__CentralFrontendOrigins__N`, and DNS/TLS for a dedicated address must point at the UI.

**Why before `UseAuthentication()`?**
Hostname resolution does not require an authenticated user. The middleware resolves the tenant purely from the `Host` HTTP header (or `X-Forwarded-Host` for proxied requests), reads the active hostname mapping from the ControlPlane database at the start of the request, and injects the resolved tenant ID into a request header.

**Resolution fallback priority in `CurrentTenantProvider`:**
1. `tenant_id` JWT claim (populated post-auth for already-authenticated requests).
2. Request header injected by `TenantResolutionMiddleware` (hostname-derived).
3. `OrgSettings:DefaultTenantId` configuration value (single-stamp deployments).
4. Throws `TenantNotResolvedException` if none of the above resolves.

**Claim vs. header precedence:** JWT claim wins, and a claim that disagrees with the resolved tenant never reaches a handler (403 at the boundary). The header is a fallback for anonymous or pre-auth paths.

**Security implication:** If a proxied request arrives with a forged `X-Forwarded-Host`, it could influence hostname-based resolution. Mitigate this by configuring `ForwardedHeadersOptions.KnownProxies` or `KnownNetworks` to only accept forwarded headers from trusted upstream addresses.

---

## Identity Isolation

- **Users and roles are tenant-owned.** `AppRole.TenantId` scopes roles like users; role names are unique per tenant (`UX_Roles_Tenant_Name`). The tenant query filter applies to both.
- **Writes stay in the tenant.** `DBContextHelper.EnforceTenantOwnership` rejects any tenant-scoped row added, modified or deleted outside the current tenant. `IdentityTenantWriteBoundary` rejects identity join rows (user roles, user and role claims, sessions, tokens) that reference another tenant's user or role.
- **Authority is live.** `LiveAuthorityMiddleware` re-reads the account, its tenant's roles and its permissions on every request; a deactivated account is refused immediately.
- **Standard roles per tenant.** `TenantRoleProvisioner` creates Member and Tenant Administrator for a tenant when it is activated (and for the host tenant in development seeding). Its job roles come from the role templates of its modules (see [module-rollout.md](module-rollout.md)). Roles created by tenant administrators stay in their tenant.
- **Tenant administrators are invited.** `POST /api/v1/control-plane/tenants/{id}/administrator-invitations` (`control_plane.manage_tenant_administrators`) works in the target tenant's own scope: it ensures the tenant's roles, creates or reuses the account, gives it that tenant's Tenant Administrator role and emails a one-time set-password link on the tenant's own UI address (the tenant must be Active and have a `DedicatedFrontendOrigin`). The password-change and MFA-enrolment gates hold the account until both are done. Inviting again re-issues the link while the account is not yet active; a failed delivery rolls the activation back. Activation and forgot-password links for any tenant with its own UI address are built on that address.
- **Platform staff.** Platform staff are host-tenant users holding direct platform permissions. `/api/v1/control-plane/staff` lists them and their history and offers StarterTemplate-style profiles (`control_plane.view_platform_staff`); changing permissions or inviting staff needs `control_plane.manage_platform_staff`. An operator can only grant or revoke permissions they hold, cannot change their own platform access, and cannot remove the last other active MFA-enrolled staff administrator. Every change, with its reason and the permissions before and after, is kept in the append-only `PlatformStaffChanges` audit.
- **Platform permissions are never on roles.** They are granted directly to host-tenant users and require MFA. Tenant IAM screens can't grant them either: `UpdateUserPermissions` refuses `control_plane.*` keys and leaves a user's existing platform grants untouched.
- **Account admission.** Every account created, renamed, restored or unlinked from a member goes through `TenantUserStore` (registered as the Identity user store). It takes a per-workspace PostgreSQL advisory lock, then:
  - refuses a username or email already used in the workspace (`DuplicateTenantIdentity`). Usernames and emails are unique **per workspace** (`UX_AppUsers_Tenant_UserName`, `UX_AppUsers_Tenant_Email`), so one person can hold accounts in different SACCOs;
  - refuses a new seat once the workspace's `MaxUsers` is reached (`TenantAccountLimitReached`). A seat is a staff account: one that is not deleted and has no `MemberId`. Members' portal accounts never count. `MaxUsers = 0` means no limit. IAM reads the limit through the ControlPlane contract `ITenantAccountLimits`.
- **Delegation.** `IamDelegation` decides who may hand out access. Assigning or removing a role needs `users.manage_roles`, and the actor must hold every permission that role carries. Granting or removing a permission (on a role or directly on a user) needs the actor to hold it. Tenant Administrator holds every permission of the tenant's modules, never a platform one. This applies to role management, user creation, employee access grants and user edits (`UpdateAdminUser` also needs `users.manage_roles` to change roles).
- **The administrator roles are protected.** A workspace's administrators hold **Tenant Administrator**, which carries every permission of the workspace's modules; `IWorkspaceAdministratorAccess` adds new ones. System Administrator is the older bootstrap role and has no holders since the module-policy migration. Neither can be renamed, deleted or given other permissions, no other role can take their names, and nobody assigns or removes them through IAM role edits. Tenant Administrator comes only from the control plane's administrator invitation.
- **Deactivated accounts stay deactivated.** An administrator invitation for an email whose account in the tenant was deactivated is refused; reactivate the account in the tenant instead.

---

## Tenant Lifecycle States

The tenant lifecycle is modelled as an explicit state machine. **No provisioning occurs unless the KYC gate is explicitly cleared by a Platform Operator.**

| Status | Meaning | Who transitions | Expected Operator Action |
|---|---|---|---|
| `PendingKYC` | Default on creation. Identity and compliance checks are outstanding. | System (on create) | Operator reviews client documents and calls `POST /api/v1/control-plane/tenants/{id}/approve-kyc` once satisfied. |
| `PendingProvisioning` | KYC cleared; transient while `approve-kyc` decides how to provision. | Operator (approve-kyc) | None. Pooled tenants go straight to `Active`; isolated tenants go to `Provisioning`. |
| `Provisioning` | An isolated-stamp provisioning attempt is running in GitHub Actions. The tenant records the attempt's `ProvisioningOperationId` and `ProvisioningDeadline`. | System (approve-kyc) | None. The workflow reports the result and the control plane activates the tenant. |
| `ProvisioningFailed` | Dispatch failed, the workflow reported failure, or the attempt passed its deadline. Infrastructure may be partial. | System (dispatch failure, failure report, or `ProvisioningTimeoutWorker`) | Diagnose the GitHub Actions run and API logs, fix the cause, then recover as described in the [onboarding runbook](tenant-onboarding-workflow.md#4-provisioningfailed-recovery). |
| `Active` | Fully operational. Tenant traffic is served. | System (provisioning result or pooled approval) or Operator (activate) | None. |
| `Suspended` | Tenant is temporarily blocked. Requests for this tenant will not be served. | Operator | Call `POST /api/v1/control-plane/tenants/{id}/activate` to restore access. |

> [!IMPORTANT]
> A tenant in any status **other than `Active`** will **not** be resolved by `TenantResolutionMiddleware`. The middleware filters on `TenantStatus.Active` only. This prevents premature data access before KYC clearance and before isolated infrastructure is ready.

> [!CAUTION]
> **Never skip the KYC gate** — even for manual internal tenants. A tenant in `PendingKYC` is a holding pen. Routing live traffic to an unverified tenant is a compliance and fraud risk.

## Automated Isolated-Stamp Provisioning

Isolated stamps are provisioned by `.github/workflows/provision-isolated-stamp.yml`, which reports its own result. The control plane trusts that report only because of three independent checks:

1. **A dedicated identity.** The workflow authenticates with a GitHub Actions OIDC token, not an IAM session. `StampProvisioningAuthentication` registers the `GitHubStampProvisioning` JWT scheme (issuer `https://token.actions.githubusercontent.com`, RS256 only, signed audience, lifetime enforced). It is never a default scheme, so IAM tokens cannot reach the endpoint and the GitHub token cannot reach anything else.
2. **A pinned workflow.** The `StampProvisioning.Complete` policy requires the exact `repository`, immutable `repository_id`, `sub` (which includes the GitHub environment), `ref`, a `workflow_ref` of `provision-isolated-stamp.yml` on that ref, and a positive `run_id`. Forks, other branches, other workflows and other environments are rejected. With `ControlPlane:Provisioning:Authentication:Enabled` off, the policy rejects every caller; enabling it without the pinned values fails at startup.
3. **A tracked attempt.** `approve-kyc` persists a new `ProvisioningOperationId` and a `ProvisioningDeadline` before dispatching. `StampProvisioningController` (`POST /api/v1/control-plane/provisioning/{tenantId}/attempts/{operationId}`) sends the report to `CompleteTenantProvisioningCommand`, which accepts it only for the current, unexpired attempt of a tenant on an isolated stamp. It requires a PostgreSQL provider and an HTTPS client origin. A repeated success report is idempotent; a report with a different destination is rejected. A failure report moves the tenant to `ProvisioningFailed`.

`ProvisioningTimeoutWorker` (enabled with `ControlPlane:Provisioning:Enabled` on the central control plane) checks every 30 seconds and fails attempts past their deadline. It also fails tenants left in `Provisioning` without an attempt, which covers rows from before attempts were tracked.

The workflow derives Azure resource names from the stamp ID (`ls` plus 12 hex characters), because stamp names are free text. The stamp's database connection string leaves Key Vault only in the masked report to the control plane, which encrypts it at rest.

Not yet ported: a database readiness check before activation, and an operator retry that starts a new attempt. Until then, recover a failed attempt as described in the onboarding runbook. GitHub settings and API configuration are listed in [deployment options](../development/deployment-options.md#isolated-stamp-provisioning).


## Future Enhancements & MUST DOs

### Self-Service Onboarding Flow (Downstream Implementation)

**Status: OUT OF SCOPE FOR BASE TEMPLATE.**

While a public-facing onboarding flow (registration -> payment via Stripe -> automated tenant provisioning) is common for SaaS products, it is highly specific to the business domain (e.g., InsurHub vs Sacco System). 
Therefore, this base template provides the foundational Tenant State Machine (KYC gate, Pending Provisioning, etc.) but leaves the actual public onboarding endpoints, Stripe integrations, and domain-specific readiness checks to the downstream applications.

When implementing this downstream, keep in mind:
**Auto-provisioning infrastructure immediately upon sign-up is dangerous (fraud, abuse, cost exploitation).** The KYC gate, already built into the Tenant State Machine, is the mechanism that prevents this.

#### Required Flow

```text
Anonymous User
  │
  ▼
Public Registration Page  ──►  POST /api/v1/onboarding/register
  │                             - Creates a User + Tenant (status: PendingKYC)
  │                             - Sends welcome/KYC-pending email
  ▼
KYC Document Submission  ──►   POST /api/v1/onboarding/kyc/submit
  │                             - Stores documents (encrypted, private blob)
  │                             - Notifies Platform Operator
  ▼
Platform Operator Review  ──►  POST /api/v1/control-plane/tenants/{id}/approve-kyc
  │                             - Transitions: PendingKYC → PendingProvisioning
  │                             - Notifies user KYC is approved
  ▼
Stripe Checkout  ──►           POST /api/v1/onboarding/payment/start
  │                             - Creates a Stripe Checkout Session
  │                             - On success webhook: marks payment verified
  ▼
Isolated Stamp Provisioning ►  (dispatched by approve-kyc for isolated stamps)
  │                             - Transitions: PendingProvisioning → Provisioning
  │                             - Records ProvisioningOperationId + ProvisioningDeadline
  │                             - Dispatches GitHubActionsStampProvisioner
  ▼
Tenant Activated  ──►          POST /api/v1/control-plane/provisioning/{id}/attempts/{operationId}
                                - Called by the provisioning workflow (GitHub OIDC)
                                - Transitions: Provisioning → Active
                                - Sends "Your account is ready" email (downstream)
```

#### Design Guidance

- **KYC Gate is Mandatory.** Even for internal/test tenants. There is no fast-path that skips `PendingKYC`.
- **Extensible Readiness Checks.** The `Tenant` entity should expose a `ReadinessChecks` value object (e.g., `KycVerified`, `PaymentVerified`, `ContractSigned`) so that new requirements can be added without schema migrations. Use `JSONB` (PostgreSQL) to store these flags.
- **Payment is Optional per Plan.** Not all tenants will require Stripe (e.g., internal enterprise contracts with invoicing). Payment verification should be a configurable check that can be bypassed by Platform Operators for specific plans.
- **Do not provision resources on webhook receipt alone.** Stripe webhooks can be replayed or forged. Provision only after an operator confirms in the Control Panel.
- **Onboarding endpoints are public (no auth required before registration).** They must be rate-limited, CAPTCHA-protected, and behind a WAF rule. Do not use the same controller or route prefix as tenant-scoped API endpoints.

#### Implementation Scope (For Downstream Applications)

- [ ] `PublicOnboardingController` — registration, KYC submission, payment start endpoints.
- [ ] `TenantReadinessChecks` value object / shadow table.
- [ ] Stripe webhook handler (`PaymentVerifiedEventHandler`).
- [ ] KYC document storage (private blob, access via API, never public URLs).
- [ ] Email notifications for each state transition.
- [ ] Blazor public onboarding pages (outside `ControlPlaneLayout`).

---

### PostgreSQL JSONB Usage

When using PostgreSQL as the primary database provider, the `jsonb` column type is available for storing flexible, schema-less data. Use `jsonb` for:

- **Tenant Readiness Checks** — storing extensible verification flags without requiring a migration per new flag.
- **Feature Flag Payloads** — arbitrary rule payloads for `IFeatureFlagService`.
- **Integration Event Metadata** — storing provider-specific wire payloads as opaque JSON beside the event record.

Do **not** use `jsonb` as a substitute for well-modelled relational data. Use it only for genuinely variable-shape payloads where a strict schema adds more cost than value. EF Core supports `jsonb` via `.HasColumnType("jsonb")` on `string` or `JsonElement` properties.

> [!NOTE]
> `jsonb` is a PostgreSQL-specific feature. PostgreSQL is the only supported provider, so no provider-specific guards or alternative configurations are needed.
