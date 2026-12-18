# Module rollout to workspaces

How a SACCO's workspace receives a module, and how its roles gain the module's permissions. LlanSacco follows
StarterTemplate's `docs/architecture/module-rollout.md`; the differences are listed at the end.

## Enabling and removing a module

A platform operator with the manage-modules permission uses Control Panel → Tenants → Manage modules. A module can be
enabled when (`ModuleAssignmentRules`):

- `DeployedModuleManifest.Modules` lists it, so this build contains its code;
- its `ModuleDefinitions` row is active and not retired;
- every module it depends on is already available to the workspace. `core` and `iam` are exempt, because every workspace
  has them.

A removed or expired module can be enabled again.

Before anything changes, the dialog shows which existing roles gain which permissions and which roles will be created
(`GET control-plane/tenants/{id}/modules/{moduleKey}/access-preview`). The operator then confirms. The preview and the
change use the same plan (`WorkspaceRoleGrants.Plan`).

A module cannot be removed while another available module depends on it. Removing one signs the workspace's users out
(`TenantModuleRevokedDomainEvent`). Permissions and roles stay, without effect, until the module returns.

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

## Differences from StarterTemplate

- Enabling a module also creates its job roles. The template leaves every role to the administrator; a SACCO expects its
  standard staff roles to be there (adoption plan, phase 5).
- There is no separate "initialize workspace" step or `TenantWorkspaceProvisioner`. Activating a tenant and inviting its
  administrator already do that work, so the template's setup screen would be a second way to do the same thing.
- The preview marks roles that will be created, because nobody holds them yet.
- `GET iam/admin/role-templates` lists templates with the roles that use them. The template reads `modules/available`,
  which does not say what a role lacks.
