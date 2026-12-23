# Module rollout to workspaces

How a SACCO's workspace receives a module, and how its roles gain the module's permissions. LlanSacco follows
StarterTemplate's `docs/architecture/module-rollout.md`; the differences are listed at the end.

## Enabling and removing a module

A platform operator with `control_plane.manage_tenant_modules` uses Control Panel → Tenants → Manage modules. A module can be
enabled when (`ModuleAssignmentRules`):

- `DeployedModuleManifest.Modules` lists it, so this build contains its code;
- its `ModuleDefinitions` row is active and not retired;
- every module it depends on is already available to the workspace. `core` and `iam` are exempt, because every workspace
  has them.

A removed or expired module can be enabled again. A module can have a last day, which the operator can change or clear later
without removing it. It stops at the midnight after that day, East Africa Time (`ModuleEndDate`).

The dialog (`GET control-plane/tenants/{id}/modules`) shows each module's name, what it needs, its last day, and why it does
not work or cannot be enabled. It uses the same rule as the module policy (`ModuleAvailability`).

Before anything changes, the dialog shows which existing roles gain which permissions and which roles will be created
(`GET control-plane/tenants/{id}/modules/{moduleKey}/access-preview`). The operator then confirms. The preview and the
change use the same plan (`WorkspaceRoleGrants.Plan`).

A module cannot be removed while another available module depends on it. Removing one signs the workspace's users out
(`TenantModuleRevokedDomainEvent`). Permissions and roles stay, without effect, until the module returns.

## Managing the modules themselves

Control Panel → Modules (`ModulesController`) changes a module for **every** workspace. Viewing needs
`control_plane.view_modules`, changing needs `control_plane.manage_modules`.

- **Module:** rename, describe, disable, enable or retire it. Disabling also stops the modules that depend on it. Retiring is
  final, and is refused while another module needs it. `core` and `iam` always stay on.
- **Pages and permissions:** change the name, menu position, icon or flag, or switch one off. Keys and paths never change,
  because the code uses them, and new ones arrive only with a release.
- **Role templates:** add or change one. `RoleTemplateRules` allows only active catalogue permissions, required ones only from
  the module and what it needs, and never both halves of a separated duty (`SeparatedDuties`). A new template becomes a role in
  every workspace with the module. A changed one waits for each administrator to apply it.
- **Flags:** a platform default, which one workspace can override. A flag with the key `enabled` switches the whole module.
- **Templates To Apply** lists the workspaces of this stamp that have not applied the latest templates.

A release that changes a seeded row writes the release's values over an operator's change to the same columns.

## What stops when a module is off

A module is off when it was removed, has expired, is switched off for everyone or by its flag, or needs a module that is off.

- `ModuleAvailabilityMiddleware` refuses signed-in requests to its `[RequireModule]` actions with 403, and its permissions no
  longer work anywhere. Provider callbacks have no session and still pass, so a payment already made is recorded.
- Its menus and pages disappear for everyone, also for administrators.
- Accounts can be linked to employees only while `hr` is on, and to members only while `membership` is on. Access already
  given stays, and can always be revoked.

`ModuleSwitchOffTests_PostgreSql` checks this for every module and lists what stops with each. A changed dependency, or a new
module, must be added there.

## What the roles receive

`IWorkspaceAdministratorAccess.GrantAvailableAsync` (roles: `WorkspaceRoleGrants`) runs when a workspace is activated, when its administrator is invited,
when a module is enabled, and every five minutes. It only adds:

| Role | What happens |
|---|---|
| Tenant Administrator | Gains every permission of the modules the workspace can use, and the workspace's own permissions. |
| A job role whose template the workspace can use and that it never had | Is created with the template's required permissions and the optional ones that work now. |
| A job role with optional permissions waiting for a module | Gains each waiting permission once, when its module arrives. |
| Any other role | Never changes. |

- **A job role is created once.** One that exists, was renamed, was deleted, or whose name the workspace uses for a role of
  its own is left alone. Permissions an administrator takes from it stay away, also when the module is enabled again.
- **Member** gets no permissions, ever. `TenantRoleProvisioner` creates it and Tenant Administrator in every workspace.
- Signed-in people get new permissions on their next request.

## Applying a role template

IAM → Roles → Role templates (`GET iam/admin/role-templates`, `POST iam/admin/roles/apply-template`) creates a role from a
template, or adds the template's permissions to a role made from it. It never removes a permission.

- The person applying it must hold every permission it gives.
- It refuses the administrator roles, Member, and a name that belongs to another role.
- It refuses a template that changed since the person opened it.
- Applying a template to its deleted role brings the role back.
- Creating a role with a deleted role's name also brings it back, without permissions or people. A role made from a template
  stays linked to it, with no version applied, so the Roles page offers the template again. No other role can be renamed to a
  deleted role's name.

Changing a template changes no existing role. Roles that existed before templates are linked to theirs with version 0
(decision D6 of the [adoption plan](module-system-adoption-plan.md)). For both, the Roles page tells administrators that new
permissions are available, and they review and apply them.

## Templates that span modules

`PermissionKeys` are required and come from the template's module and its dependencies. `OptionalPermissionKeys` may come
from any other module, never `control_plane.*`. A teller, for example, takes loan repayments only where the SACCO uses
Loans. Optional permissions whose module is off are kept in `AppRole.PendingOptionalPermissionKeys`. One that an
administrator gives by hand leaves that list, so removing it later is final.

## Stamps and failures

The assignment is in the control-plane database and the roles are in the workspace's, so they cannot share a transaction.
The control plane commits first. If this host does not serve the workspace's stamp, or saving the roles fails, the module
stays enabled and the request succeeds.

`WorkspaceAdministratorAccessWorker` runs on every API host and repeats the grant every five minutes for the active
workspaces of its own stamp (all of them when `Tenant:DeploymentStampId` is unset). It also delivers a permission added to
an enabled module by an upgrade. One unreachable workspace does not block the others. Concurrent grants change the role's
concurrency stamp, or meet its unique name, so only one succeeds.

## Upgrading a deployment to modules

Do this once for each database that last ran a release from before modules (before migration
`MoveAdministratorsToTenantAdministrator`).

### Before

1. Back up the database.
2. Run the queries below, which change nothing. Rename one of each pair that clashes, otherwise the migrations stop with a
   message naming the workspaces. Nothing of the stopped migration is kept.

```sql
-- 1. Roles whose names become standard roles. Expect no rows. Rename or delete each one.
SELECT r."TenantId", r."Name"
FROM "Roles" r
WHERE NOT r."IsDeleted"
  AND (r."NormalizedName" = 'TENANT ADMINISTRATOR'
       OR (r."NormalizedName" = 'MEMBER'
           AND (EXISTS (SELECT 1 FROM "RoleClaims" c WHERE c."RoleId" = r."Id")
                OR EXISTS (SELECT 1 FROM "Roles" o WHERE o."TenantId" = r."TenantId"
                           AND o."NormalizedName" = 'CUSTOMER (MEMBER)' AND NOT o."IsDeleted"))));

-- 2. Workspaces whose identifiers or host names differ only in case, spaces or a trailing dot. Expect no rows.
SELECT lower(btrim("Identifier")) AS clash, count(*) FROM "Tenants" GROUP BY 1 HAVING count(*) > 1
UNION ALL
SELECT lower(rtrim(btrim("HostName"), '.')), count(*) FROM "Tenants" GROUP BY 1 HAVING count(*) > 1;

-- 3. Modules with an end date still to come. Each stops working on that date.
SELECT t."DisplayName", m."ModuleKey", m."ExpiresAt"
FROM "TenantModules" m JOIN "Tenants" t ON t."Id" = m."TenantId"
WHERE m."IsActive" AND m."ExpiresAt" > now();

-- 4. Modules that were removed or have expired. The upgrade switches them on again, see step 2 below.
SELECT t."DisplayName", m."ModuleKey", m."IsActive", m."ExpiresAt"
FROM "TenantModules" m JOIN "Tenants" t ON t."Id" = m."TenantId"
WHERE NOT m."IsActive" OR m."ExpiresAt" <= now();
```

3. For query 3, clear or change each end date that is not meant to stop the module. Before modules, end dates had no effect.

### After

1. Check that administrators can sign in. They now hold Tenant Administrator, which always needs two-step verification.
2. In Control Panel → Tenants → Manage modules, remove the modules a workspace should not have. The upgrade gives every
   existing workspace every module, because that is what they could use before.
3. Ask each workspace's administrator to open IAM → Roles → Role templates and review what each template would add. Roles that
   existed before gain nothing until then.
4. Check who can change modules for every workspace. The upgrade gives it to everyone who could manage platform staff:

```sql
SELECT u."UserName"
FROM "UserClaims" c JOIN "Users" u ON u."Id" = c."UserId"
WHERE c."ClaimType" = 'permission' AND c."ClaimValue" = 'control_plane.manage_modules' AND u."IsActive";
```

Live M-Pesa payments are set up separately: see "M-Pesa Daraja" in the
[environment checklist](../development/environment-configuration-checklist.md).

## Differences from StarterTemplate

- Enabling a module also creates its job roles. The template leaves every role to the administrator; a SACCO expects its
  standard staff roles to be there (adoption plan, phase 5).
- There is no separate "initialize workspace" step or `TenantWorkspaceProvisioner`. Activating a tenant and inviting its
  administrator already do that work, so the template's setup screen would be a second way to do the same thing.
- The preview marks roles that will be created, because nobody holds them yet.
- `GET iam/admin/role-templates` lists templates with the roles that use them. The template reads `modules/available`,
  which does not say what a role lacks.
- Operators cannot create modules, pages or permissions, or change dependencies. In the template such an entry waits for code
  of the same key; here it would only be an entry that does nothing, and wrong dependencies could stop every workspace.
- The template's initial-audience roles of a page are not offered, because LlanSacco's menus follow permissions only.
