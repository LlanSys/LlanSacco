# Multi-tenant Microsoft and Google sign-in

Status: **accepted**, adapted from StarterTemplate's design (template #53). Delivery in LlanSacco:

| Step | What | State |
| --- | --- | --- |
| 1 | A Microsoft email proves an invitation only with `xms_edov` | Done (#72) |
| 2a | Directory bindings, backend, enforcement off | Done (#73) |
| 2b | Admin Center → Sign-In Directories page (`/admin/sign-in`); Control Panel → Tenants → *Sign-in directories* release dialog | Done |
| 3 | Multi-tenant Microsoft (`organizations/v2.0`), per-directory issuer validation, `tid`+`oid` keys, enforcement on by default | Done |
| — | Accounts on first sign-in ("auto-join", template #60) | **Not adopted**: see Decisions |

When behaviour changes, update `AGENTS.md` (IAM And Security) and the [environment checklist](../development/environment-configuration-checklist.md).

## Decision

Each deployment uses **one Microsoft Entra app registration** and **one Google OAuth client**. Microsoft or Google authenticates the person; LlanSacco then decides whether they may enter a SACCO's workspace.

Each workspace is bound to the Microsoft directories (`tid`) and Google Workspace domains (`hd`) its staff come from. A directory or domain belongs to only one workspace. Once enforcement is on, a token from anywhere else is refused, even though Microsoft or Google authenticated it.

**Directories are invitation-only.** A binding lets people who already have an account in the workspace sign in with that provider. It never creates an account. A SACCO admits people through its own processes (member vetting, KYC and approval for members; employee onboarding for staff), so an account always comes from an invitation, an employee access grant or an administrator, and is then linked through an activation link or Connect.

Not in scope: an app registration per customer, SAML, SCIM, personal Microsoft accounts, and accounts created at sign-in.

## Rules

1. **The workspace is resolved first, then the directory is checked.** A sign-in is never routed by `tid` or `hd`. The callback knows the workspace from the protected OIDC state, and the token's directory must be one of that workspace's active bindings for that provider.
2. **One directory or domain, one workspace.** An active binding for a provider and directory is unique across the whole database (filtered unique index on `Provider`, `DirectoryKey`). A workspace may have several.
3. **The Microsoft issuer is validated per directory, not switched off** (step 3). `tid` must be a GUID and `iss` exactly `https://login.microsoftonline.com/{tid}/v2.0`. This affects only the external OIDC handlers.
4. **Google is bound by `hd`, never by email domain.** A Google token without `hd` (consumer Gmail) can't be bound and, under enforcement, is refused for a workspace with a Google binding. `email_verified` must be true wherever an email is used.
5. **A binding needs two gates, and only signed tokens count.**
   - Gate 1 (LlanSacco): a workspace administrator with `sign_in.manage`, on an MFA-enrolled account, creates a binding link.
   - Gate 2 (the identity provider): for Microsoft, admin consent is requested, then a sign-in from that directory produces a **signed** token. For Google, a verified user of that Google Workspace signs in.
   - The admin-consent reply is entirely unsigned (`tenant`, `admin_consent`). It is only an expectation that the signed token's `tid` must match. The directory always comes from the signed token, never from typed text or URL parameters. Whether a non-admin member of a customer's directory can complete the binding depends on that customer's Entra user-consent setting; rule 2 and platform release limit the damage.
6. **Directory roles are not checked.** Entra `wids` aren't read. Who may change workspace settings is decided by LlanSacco's own permissions.
7. **No binding, no sign-in** (once enforced). Without an active binding for a provider, that provider's sign-in and Connect are unavailable for the workspace. The exception is accepting an activation link before the workspace has any binding for that provider, where rule 8 protects the step.
8. **A Microsoft email is trusted only when Microsoft says the domain is verified** (`xms_edov=true`); Google needs `email_verified=true`. This applies to accepting an activation link with a provider.
9. **External identities are keyed by stable provider identifiers, never by email.** Today `SHA256(issuer + "\n" + sub)`. From step 3, Microsoft becomes `SHA256("entra\n" + tid + "\n" + oid)`.

## Data model (IAM-owned, tenant-scoped, `Features/IAM/ExternalSignIn`)

**`WorkspaceSignInBinding`**: `Provider` (`EntraId`/`Google`), `DirectoryKey` (lower-case `tid` or `hd`), `DirectoryLabel` (display only: the UPN domain or `hd`), `BoundByUserId`, `BoundAt`, `ReleaseReason`, soft delete. Unlike the template, it has no `AccountCreation`/`AutoJoinRoleId` columns, because LlanSacco is invitation-only.

**`SignInBindingRequest`** (gate 1): `Provider`, `TicketHash` (SHA-256; the ticket is shown once), `RequestedByUserId`, `RequestedAt`, `ExpiresAt` (7 days, so the link can be forwarded to the customer's IT administrator), `ConsumedAt`, and revocation by soft delete.

**Permissions**: tenant `sign_in.view` and `sign_in.manage` (System Administrator holds them through its implicit full access; other roles get them through the access catalogue), and the platform permission `control_plane.release_sign_in_binding` (a direct grant to platform staff, never on a role).

## Flows

- **Bind** (`POST /api/v1/iam/sign-in/bindings/requests`, `sign_in.manage`, MFA-enrolled):
  1. Returns the link `{PublicApiOrigin}/api/v1/iam/auth/sso/bind?workspace={id}&ticket={ticket}` once.
  2. Opening it validates the link without using it.
  3. For Microsoft, it redirects to admin consent (`/organizations/v2.0/adminconsent`, state data-protected for 30 minutes), then to a sign-in. For Google, it goes straight to sign-in.
  4. The callback reads `tid`/`hd` from the signed token, checks it against the consented directory (Microsoft), consumes the link and creates the binding. It audits `SignInBindingAdded`.
  5. The person lands on `/iam/sign-in-binding?result=connected|taken|consent|directory|invalid|failed` on the workspace's own UI address (or the first `ExternalSignIn:ClientOrigins` entry). The address never contains directory details.
- **Revoke a link / remove a binding**: `sign_in.manage`, soft delete, audited. Removing a binding keeps account links, but they can't sign in under enforcement until a matching binding exists again.
- **Release (platform staff)**: `POST /api/v1/control-plane/tenants/{id}/sign-in-bindings/{bindingId}/release` with `control_plane.release_sign_in_binding` and a written reason (10–500 characters). It runs in that workspace's scope and is audited as `SignInBindingReleased`.
- **Sign-in and Connect**: with `ExternalSignIn:RequireDirectoryBinding=true`, the callback checks rules 1, 4 and 7 before looking up the account and returns the generic `identity` error on refusal.

## Configuration

- `ExternalSignIn:RequireDirectoryBinding` defaults to `true`. An environment may set it to `false` only while its workspaces bind their directories (locally `APP_REQUIRE_SIGN_IN_DIRECTORY_BINDING`).
- `EntraId:TenantId` is removed: the authority is `https://login.microsoftonline.com/organizations/v2.0`, and each token's issuer must be its own directory's v2 issuer (`MicrosoftIssuer`).
- Entra app registration: supported account types *Accounts in any organizational directory (multitenant)*; web redirect URIs for the sign-in callback and the admin-consent callback `{PublicApiOrigin}/api/v1/iam/auth/sso/bind/consent` (per public API origin and stamp); the optional ID-token claim `xms_edov`; publisher verification (without it, many organizations can't consent).
- **Existing Microsoft links** stop matching after the switch (new issuer, new key). Their users connect Microsoft again once from Security. External sign-in was off by default, so none are expected.
- Google: an External OAuth consent screen with scopes `openid email profile`.

## Decisions

| Date | Question | Decision |
| --- | --- | --- |
| 2026-12-03 | (Template) Must existing Microsoft links survive the switch to v2/`tid`+`oid`? | No; users reconnect once from Security. |
| 2026-12-03 | (Template) Check `wids` for the binding user? | No; signed token after consent, LlanSacco permissions. |
| 2026-12-03 | (Template) Can one directory serve several workspaces? | No; one active binding per directory, platform release for disputes. |
| 2026-12-06 | Create accounts on first sign-in from a bound directory (template #60)? | **No.** SACCO members need vetting, KYC and approval, and staff are onboarded as employees. Directories stay invitation-only, with no "New People" setting. |
