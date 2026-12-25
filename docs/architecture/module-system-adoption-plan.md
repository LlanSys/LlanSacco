# Plan: move LlanSacco onto the template's module system

Status: all decisions agreed 2026-12-11. D6 was changed by the product owner; D6a and D8 were added after a review of SACCO practice. Phase 0 is merged in LlanSacco (D8 in #102, D7 in #103); D6a is merged in StarterTemplate (LlanSys/starter-template#94). Phase 1 (data model, #117) is merged. Phase 2 is done except for the items listed under it as held back. Phase 3 (#127) and the first part of phase 4 (menus and pages, #133) are merged. Phase 4 is done (#133, #134, #135): modules are enforced, and every workspace has its menus and permissions. Phases 5 (#137) and 6 (#138) are merged. Phase 7 is built, which completes the plan. What it leaves for other work is listed under [After this plan](#after-this-plan).

## Why

StarterTemplate is LlanSacco's baseline. A product deviates from it only where the template cannot give it what it needs. Module handling is not such a case: the template already has a complete module system, and LlanSacco has an older, weaker one.

What LlanSacco's modules do today:

| Behaviour | LlanSacco today | Template |
|---|---|---|
| Menus of a disabled module are hidden | Only for IAM and Showcase. Every SACCO menu requires `Core`, so disabling Banking or HR hides nothing. | Yes, by the module that owns the page. |
| API calls into a disabled module are refused | No. Only permission claims are checked. | Yes. `PermissionAuthorizationHandler` asks `IEffectiveModulePolicy`; `[RequireModule]` returns 403. |
| An expired module stops working | No. `ExpiresAt` is stored but never read. | Yes. |
| A module whose dependency is missing stops working | No dependencies are recorded. | Yes. `DependencyKeys`, resolved by `ModuleDependencyGraph`. |
| A role cannot hold a disabled module's permissions | No. | Yes, through `UpdateRolePermissions`, `UpdateUserPermissions` and `IamDelegation.CanChangeRolesAsync`. |
| Enabling a module gives the workspace administrator its permissions | Not needed today: administrators hold System Administrator, which passes every check. | Yes. `IWorkspaceAdministratorAccess` grants them, and a worker retries every 5 minutes. |
| Operators manage modules, pages and permissions in the Control Panel | Only per-tenant on/off, from a hard-coded list (IAM, HR, Banking, Shared). | Yes. Module definitions, catalogue, feature flags, and per-tenant assignment. |

With the template's system, selling LlanSacco as one package or module by module is only a matter of which modules a workspace gets. Nothing else changes.

## Target

LlanSacco uses the template's module system unchanged: entities, policy, enforcement, Control Panel pages, and workspace administrator access. LlanSacco supplies only its own data:

- its modules and their dependencies;
- the pages each module owns (`DeployedModuleManifest`);
- which module owns each permission and menu;
- its role templates.

Where LlanSacco must differ from the template, the difference goes in `AGENTS.md` with the reason.

## Proposed modules

These follow the feature folders and the dependencies the code already has. `Core` and `IAM` are essential, as in the template: every workspace has them and they cannot be disabled.

| Module key | Covers (permission contexts / folders) | Depends on | Notes |
|---|---|---|---|
| `core` | Dashboard, organisation settings, departments | — | Essential. |
| `iam` | IAM, `menus.*` (Platform context) | — | Essential. See decision D3 on its link to HR. |
| `accounting` | Accounting (8 permissions), financial years, ledger | — | Depends on no other product area. |
| `membership` | Membership (4) | — | Uses only IAM. |
| `banking` | Banking (7), Dividends (3), Savings, Shares, Deposits, FOSA, guarantor reservations | `accounting`, `membership` | Posts journals to Accounting (39 references). |
| `loans` | Loans (9) | `accounting`, `banking`, `membership` | Uses Banking for guarantor reservations and savings. |
| `checkoff` | CheckOff (3) | `banking`, `loans`, `membership` | Posts to savings, shares and loan repayments. |
| `hr` | HR (14), payroll | — | See D3. |
| `cutover` | Cutover (3), data take-on | `accounting`, `banking`, `loans`, `membership` | See D4. |
| `payments` | Shared context, `payments.*` (3) | — | Same key as the template. Replaces the "Shared" choice in today's dialog. |
| `showcase` | Template showcase page | — | Template module. Today it is switched on globally by `ShowcaseSettings`. |

`ControlPlane` permissions (`control_plane.*`) belong to no module. They are platform permissions, as in the template.

Code references between product areas must follow the dependency direction above. One does not today:
- **Banking ↔ Loans.** Banking has 8 references to Loans (guarantor DTOs and events), and Loans has 6 to Banking.
- The template refuses circular module dependencies (`ModuleDependencyGraph.IsAcyclic`), so this cycle must go. See D7.

Phase 2 checks every other direction.

## Decisions

D1–D5 and D7 are accepted as recommended. D6 was changed: the SACCO role templates are part of this work, not a later one. D6a and D8 follow from it.

**D1. Existing workspaces.** Today, every workspace can use every module. After the move, a workspace can use only the modules it is assigned.
- Recommended: on migration, assign every existing workspace every module it has data or menus for. In practice that is all modules, so nobody loses access. Operators then remove modules deliberately.
- New workspaces get the essential modules plus whatever the operator picks. Today they get none.

**D2. Workspace administrators.** LlanSacco invites workspace administrators as System Administrator, which passes every permission check without any claims. The template has no such bypass: everyone, System Administrator included, needs the permission claim and an available module.
- Recommended: adopt the template's model. A workspace's administrator gets the **Tenant Administrator** role (template key `iam-administrator`), which holds every available permission as claims. System Administrator stays only as the bootstrap role.
- The migration must give each existing workspace a Tenant Administrator role holding all available permissions, and move its current System Administrators to it. Otherwise every administrator loses access on deployment. This is the largest risk in the plan.

**D3. IAM and HR.** IAM's infrastructure uses HR employees (granting system access to an employee). If HR can be disabled, that path must still work, or HR must be essential.
- Options: make `hr` essential, or have IAM tolerate a missing HR module (employee access only offered when `hr` is available).
- Recommended: make HR optional and hide employee-based access when HR is off. Not every SACCO runs payroll in LlanSacco.
- As built: without `hr`, nobody can give an employee access or link a new account to one; without `membership`, the same goes for members. Access can always be revoked. IAM's code still refers to HR types, see [After this plan](#after-this-plan).

**D4. Cutover.** Is Cutover a module operators sell and switch, or an onboarding tool every new workspace needs for a while?
- Recommended: a normal module, enabled for a workspace while it migrates its data in.

**D5. Showcase.** Keep the global `ShowcaseSettings` switch, or manage Showcase per workspace like the template?
- Recommended: per workspace, as in the template. Drop the global switch.

**D6. SACCO role templates (decided: in scope).** LlanSacco creates 17 SACCO roles per workspace, all without permissions. Teller, Credit Officer and Accountant are examples. This work defines a role template for every job role and implements them in full. The roles are in "Appendix: SACCO role templates".
- Each template is a catalogue `RoleTemplate` entry with a version. Workspace administrators apply it from IAM, as in the template (`ApplyRoleTemplateHandler`). Applying it creates the role, or adds the template's missing permissions to an existing role, and records the version.
- **New workspaces:** provisioning applies the templates of their enabled modules automatically. Enabling a module later applies that module's templates too.
- **Existing workspaces:** their 17 roles are linked to the templates by name (`TemplateKey`), but the permissions are **not** added automatically. Adding them would give access to everyone who holds those roles today. Each workspace administrator reviews and applies them. The Control Panel shows which workspaces have not applied them yet.
- **Segregation of duties:** whoever prepares or creates does not approve, in every template. Tests enforce this (phase 7).
- The appendix follows a review against SACCO practice, which changed several roles:
  - **Customer** is replaced by **Member**, before phase 3 (decided 2026-12-16). Members are owners, not staff, so the role never holds permissions (see phase 2).
  - **New roles:** HR Officer, Payroll Officer and Payroll Approver. Whoever maintains employees does not run payroll, and whoever runs payroll does not approve it.
  - **Finance Manager (new)** makes the staff finance approvals: journals, opening balances and closing financial years. The **Treasurer**, often an elected board official in SACCOs, gets read-only oversight.
  - **Branch Manager** approves standard member applications. The Compliance Officer gets read access. Sending high-risk applications to Compliance needs a workflow LlanSacco does not have yet: politically exposed persons, watch-list or sanctions hits, corporate members. That is a follow-up feature, outside this plan.
  - **Duplicate payroll permissions:** `payroll.view` and `payroll.manage` are retired in favour of `hr.payroll.view/run/close/settings`, without moving anyone's claims (see phase 2).
  - Permission keys keep LlanSacco's `resource.action` form. Nothing is renamed, only de-duplicated.
- The `Roles` enum changes to match: `Member` replaces `Customer`, and it gains `FinanceManager`, `HrOfficer`, `PayrollOfficer` and `PayrollApprover`.

**D6a. Roles that span modules (decided: option B, in StarterTemplate first).** Several SACCO job roles cross optional modules:
- a Teller takes savings deposits (`banking`) and loan repayments (`loans`) in one visit at the window;
- an Auditor reads every module.

Splitting these jobs into per-module roles ("Teller" plus "Loan Cashier") would make staff switch roles in the middle of serving a member. Instead, a role template gets **optional permissions**: permissions from modules outside its own module and dependencies, used only while their module is enabled.

What already works in the template: every request checks both the permission claim and its module (`PermissionAuthorizationHandler` with `IEffectiveModulePolicy`). A user's effective permissions are therefore already their role permissions limited to enabled modules, and switching Loans off hides a Teller's repayment permission at once.

What changes in StarterTemplate:
1. `ModuleCatalogueEntry` for a `RoleTemplate` gets `OptionalPermissionKeys`. `SaveCatalogueEntryHandler` accepts optional keys from any module, but never `control_plane.*`.
2. `ApplyRoleTemplateHandler` grants the required permissions (failing if any is unavailable, as now) plus the optional permissions that are available. Enabling a module later tops up roles created from such a template, on the same path as `IWorkspaceAdministratorAccess` (on enable, and from the five-minute worker). It only adds, as today.
3. `IamDelegation.CanChangeRolesAsync` and `UpdateRolePermissions` stop refusing a template role because it holds an unavailable permission, as long as the template lists that permission as optional. Other unavailable permissions are still refused, as now.

This ships in StarterTemplate with its tests, then LlanSacco ports it in phase 2.

**D7. Banking and Loans.** Guarantor reservations pass between the two in both directions.
- Recommended: Loans depends on Banking, as in the table. The guarantor contracts Banking uses (DTOs and integration events) move to a shared contracts namespace that both may reference. Banking then reacts to loan events without referencing the Loans feature.
- Alternative: one `lending` module covering Banking and Loans. Simpler, but a SACCO could not then buy savings without loans.

**D8. Approval independence in the approval code (decided).** Role templates keep duties in separate roles, but one person may hold two roles. The control that matters is in each approval: the approver must not be the person who prepared the item.

LlanSacco already refuses self-approval in:
- `ApproveMember` and `RejectMember`;
- `ApproveLoan`;
- `ApproveDividend`;
- `ApproveSavingsInterest`;
- `ApproveOpeningBalanceBatch`.

It does not yet in:
- **`DisburseLoan`.** The disburser must differ from the loan's approver and its creator.
- **`ClosePayrollPeriod`.** The closer must differ from whoever ran the period. This needs the runner recorded on the period.
- **`PostCheckoffBatch`.** The poster must differ from the preparer.
- **Journal approval (`transactions.approve`).** There was no approval: manual journals posted at once. Journals entered by staff now wait for approval by someone other than the preparer (`ApproveJournal`, `RejectJournal`); system postings still post directly.

These checks go in their own pull request before phase 1, because they do not depend on modules (phase 0).

Journal approval was added in LlanSys/LlanSacco#105 and #106. Withdrawal, reversals (including reversals of system postings where the money moved), approval limits and branches follow in the [journal controls programme](journal-controls-programme.md). Its permissions are already in the appendix below.

## Phases

Each phase is one pull request that leaves `main` working. Phases 1–3 change no behaviour: everything stays allowed until phase 4 switches enforcement on.

### Phase 0: prerequisites
- Merge LlanSys/LlanSacco#100 (patched packages) and #99 (Testcontainers fallback).
- StarterTemplate: build optional role-template permissions (D6a), with tests, and merge them.
- LlanSacco: add the missing self-approval checks (D8), each with a test, in their own PR.
- If D7 keeps Banking and Loans separate, remove the Banking → Loans references first, in their own PR, with no change in behaviour.
- Read the template's `docs/architecture/module-rollout.md` and the files listed under "Template sources".

### Phase 1: data model
- ControlPlane: add `ModuleDefinition` (with `DependencyKeys`, `IsRetired`), `ModuleCatalogueEntry` and `ModuleFeatureFlag`, with their configurations, as in the template.
- IAM: add `Permission.ModuleKey`, `AppRole.ModuleKey`, `AppRole.TemplateKey`, `AppRole.TemplateVersion`, and `NavigationOverrides`.
- As built, these differ from the template:
  - `Permission.ModuleKey` is nullable and has no default. The template defaults it to `iam`, which would mislabel every permission until phase 2, and `control_plane.*` permissions have no module at all.
  - The three Control Plane tables start empty. Phase 2 seeds them.
  - `NavigationOverrides` is unique per workspace and page among rows that are not deleted, so a removed override can be added again.
  - The `RowVersion` columns have an empty default so rows can be inserted. The application writes the row version on every save; the default alone does not detect conflicts.
  - Repositories for these tables come with the first phase that uses them.
- Write new LlanSacco PostgreSQL migrations for these. Do not copy the template's migrations: the starting schemas differ.
- Put new migrations in one folder per context. Today IAM and CheckOff migrations are split across two folders. Note this in the PR, without moving the old ones.

### Phase 2: registries and seed data

Done:
- `DeployedModuleManifest`, `ModuleImplementations`, `ModulePageBindings`, `ModuleDependencyGraph`.
- Seeds: module definitions, the catalogue (pages, permissions and `iam-administrator`), the module of every permission, and the Membership permission context.
- `payroll.view` and `payroll.manage` are retired: removed from the seeds, the catalogue, and the roles and users that held them. Nobody was given `hr.payroll.*` in exchange. No endpoint checked the old permissions, so moving their claims, as first planned below, would have granted new access to pay data and payroll runs (decided 2026-12-16).
- The SACCO role templates from the appendix, in `RoleTemplateSeed`, with `ModuleCatalogueEntry.OptionalPermissionKeys` and `AppRole.PendingOptionalPermissionKeys` from D6a. They are data only: no role has them, and nothing can apply them until phase 5.
- The `Roles` values `FinanceManager`, `HrOfficer`, `PayrollOfficer` and `PayrollApprover`. New workspaces get these four roles, without permissions like the others. Existing workspaces do not get them yet.
- `Member` replaces the `Customer (Member)` role, which portal access gives to members (migration `ReplaceCustomerRoleWithMember`):
  - People who hold the old role keep it under the new name. Permissions an administrator had added to it are removed, because they are staff permissions.
  - A workspace's own role named Member that has permissions, or stands beside a Customer role, stops the upgrade with a message naming the workspace: someone renames or deletes it first (decided 2026-12-16; no "(custom)" copies). Without permissions and without a Customer role, it stays as the Member role.
  - The role cannot be renamed, deleted or given permissions. Applying a role template (phase 5) must refuse it too.
  - What members can do is limited to the `[MemberSelfService]` actions, all about guarantees. Each finds the signed-in member through `ICurrentMemberResolver`, and tests check that another member's records are refused.
- The dependency check, as `ContextDependencyTests.Product_Modules_Depend_Only_On_The_Modules_They_Declare`. The backend matches the table.

As built:
- Every module except `core` also depends on `core`, as in the template.
- The Departments page belongs to `hr`, like its permissions. The table above places departments in `core`, but the appendix gives `departments.` to `hr`.
- A template's title is the name workspaces already use for that role, such as "Internal Auditor" for Auditor, so phase 3 can link existing roles by name.
- Two appendix permissions do not exist yet, so the templates leave them out: `checkoff.reverse` and `checkoff.reverse.approve`, which phase 8 of the [journal controls programme](journal-controls-programme.md) adds. (`transactions.reverse` was added with journal reversals; `transactions.approve.senior` and `journal-approval-policy.manage` with approval limits; `banking-transactions.reverse` and `banking-transactions.reverse.approve` with Banking reversals; `loans-transactions.reverse` and `loans-transactions.reverse.approve` with loan reversals.) The change that adds one also adds it to its templates and raises their version. The separation-of-duties test already knows these pairs.
- The D6a code that applies a template and grants its pending permissions comes with the services it extends: the policy in phase 3, the role editor and delegation rules in phase 4, and applying templates in phase 5.
- Permissions administrators created themselves keep no module. Phase 4 must decide how they are treated before enforcement.

Held back, because the code differs from what this plan assumed:
- **Menus keep `RequiredModule = core` until phase 3 has assigned modules.** Navigation already hides menus of modules a workspace does not have, so changing them first would hide Accounting, Loans, Membership and Checkoff. The catalogue already holds each page's real module.

Fix before phase 4 enforces modules, because the browser app crosses modules the backend does not:
- Member details (`membership`) embeds Banking's savings, shares and FOSA panels.
- Guarantor requests (`membership`) links to a Loans page.
- The Checkoff menu sits under HR, and its page links back to HR, so Checkoff would disappear for a workspace without `hr`.

Original scope:
- Add `DeployedModuleManifest` with the modules above, and the page→module map for every LlanSacco page.
- Port `ModuleImplementations`, `ModulePageBindings` and `ModuleDependencyGraph` unchanged, together with the optional role-template permissions from D6a.
- Seed `ModuleDefinitions` with the table above, including dependencies.
- Set `Permission.ModuleKey` for all 86 permissions from their context, using the mapping above. `control_plane.*` gets none.
- Change every menu's `RequiredModule` from `core` to its real module.
- Derive the catalogue from `MenuItemSeed` and `PermissionSeed`, as the template's `ModuleCatalogueSeed` does, and add the `iam-administrator` role template.
- Seed the SACCO role templates from the appendix, each under its owner module, with version 1.
- Retire the duplicate payroll permissions (replaced by the decision above):
  - Move existing `payroll.view` claims to `hr.payroll.view`.
  - Move `payroll.manage` claims to `hr.payroll.run` only. The old permission also covered closing, which is now a separate person's job, so the migration lists the roles and users it changed for workspace administrators to review.
  - Then deactivate both old permissions.
- `Roles` enum: replace `Customer` with `Member`, and add `FinanceManager`, `HrOfficer`, `PayrollOfficer` and `PayrollApprover`.
- Use lowercase module keys everywhere new. Matching stays case-insensitive, as in the template.
- Add Membership to the IAM permission-context reference data; it is missing today.
- Check the code dependencies between product areas against the table, and record any mismatch.

### Phase 3: policy, without enforcement
As built:
- `EffectiveModulePolicy` decides what a workspace may use: assigned, active, not expired, every dependency available, not switched off by a flag, and the workspace active.
- `ModulePolicyObserver` logs the warning `ModuleAccessWouldBeRefused` with the endpoint, permission, reason, workspace and user. It never changes the answer.
- `AssignModulesToExistingWorkspaces` gives every existing workspace every module. It switches inactive and expired assignments back on, because today they do not restrict anything. An end date still to come stays, so **operators should check assignments with an end date before phase 4**.
- `MoveAdministratorsToTenantAdministrator` creates Tenant Administrator in each workspace with every workspace permission, moves the System Administrators to it, and links the job roles to their templates by name. Linked roles have `TemplateVersion` 0: never applied, no permission added. A workspace's own role already called "Tenant Administrator" stops the upgrade with a message naming the workspace, before anything changes, because taking it over would give its people full access.
- Until phase 4, Tenant Administrator also passes permission checks by name, like System Administrator.
- Each menu now requires its real module. A menu an administrator had changed keeps their choice.
- `ShowcaseSettings` is gone (D5): Showcase follows the workspace's modules.
- The API required four `tenant-settings.*` permissions that were never seeded, which the System Administrator bypass hid. They are seeded now, under `core`.
- Adding or removing a workspace's module is now saved. The handlers loaded the workspace untracked, so the Control Panel reported success and nothing changed. Adding an expired module renews it.
- Brought forward from phase 5, so that no new System Administrators appear after the migration: the administrator invitation, `TenantRoleProvisioner` and the development seed all use Tenant Administrator, and both administrator roles always need MFA.

The log does not cover:
- endpoints without `[RequirePermission]`: two guarantor actions, one loan application action, and some IAM and payment endpoints. Phase 4's `[RequireModule]` must cover them;
- permissions administrators created themselves, which the policy counts as `iam`.

Fixed in phase 4: permissions and menus are seeded only under the first workspace, and their query filter hides them from every other one. Other workspaces therefore have no menus, and their administrators cannot grant built-in permissions. Navigation and the access catalogue should come from the module catalogue.

**Menus and pages follow the user's permissions (first part of phase 4, built).** `PageAccess` in the shared kernel lists the permissions each shipped page needs to load its data. Menus and pages both use it: a section appears when the user can open at least one page in it, and a page refuses the same users its menu is hidden from. A Teller now sees Banking and Membership, and no longer sees Accounting, HR or Loans. Section pages show only the buttons and statistics the user may use. A permission set on a menu entry still applies on top. `PageAccessTests` fails when a page has no rule.

Original scope:
- Port `IEffectiveModulePolicy`, `EffectiveModuleAccess` and `EffectiveModulePolicy` unchanged. Expiry and dependency resolution come with them.
- Make `TenantModuleResolver` wrap the policy, as in the template.
- Data migration for existing workspaces, as decided in D1 and D2:
  - assign modules;
  - create the Tenant Administrator role with the available permissions;
  - move existing workspace System Administrators to it.
- Log, without refusing, any request that would be refused once enforcement is on. Run this way in development and staging until the log is empty for normal use.

### Phase 4: enforcement
As built:
- `PermissionAuthorizationHandler` allows a workspace permission only when the user holds it and its module is available. No role passes without the permission; administrators hold theirs through Tenant Administrator. `ModulePolicyObserver` and `RoleAccessRules.HasFullWorkspaceAccess` are gone.
- `[RequireModule]` is on every controller of an optional module, and `ModuleAvailabilityMiddleware` refuses signed-in requests to a module that is off. This covers member self-service, which needs no permission. Provider callbacks have no session and still pass, so a payment already made is recorded.
- `GetCurrentUser` returns only permissions that work now, plus the workspace's modules. Menus, pages and buttons follow them. Pages without a permission use `[RequireModuleAccess]`.
- Navigation also hides an entry whose page belongs to a module that is off, whatever module the entry itself names.
- Added role, user and menu permissions must exist in the catalogue and be available. Ones already held may stay while their module is off. A role can be given only when its permissions work, except those its template lists as optional; it can always be taken away.
- Built-in permissions are checked against the module catalogue, so administrators of every workspace can grant them, not only those of the first one. They cannot be changed or deleted.
- Permissions a workspace adds itself count as `iam`, as in the template, and go to its Tenant Administrator role when created (`IWorkspaceAdministratorGrants`).
- **Brought forward from phase 5:** a new workspace gets `core` and `iam`. Without them nobody could use it. They cannot be removed or given an end date. `AssignEssentialModules` gives them to workspaces that lack them, and `GrantAdministratorsEveryPermission` gives Tenant Administrator any permission added since the role was created.
- Checkoff has its own sidebar entry, because it was reachable only through HR & Payroll and a workspace can have it without HR.

**Menus, permissions and choices for every workspace (last part of phase 4, built).**
- `IEffectiveNavigation` builds a workspace's menus from the pages in the module catalogue, the workspace's `NavigationOverrides`, and the menus it added itself. Permission lists and the choices for new permissions and menus (contexts, resources, actions, placements, icons, routes) come from the catalogue in the same way (`WorkspacePermissions`, `IWorkspaceReferenceData`).
- A workspace can rename, move, reorder, hide or reset a built-in menu. It cannot delete it or point it at another page. The permission of the page always applies; a permission chosen for the menu is asked for as well.
- `ExpectedVersion` refuses a change made from an old copy of the menu.
- Every built-in menu can now be saved, including those inside Admin. A menu may keep the parent and placement it has; a new parent must share its placement.
- The first workspace still has stored rows from before the catalogue. They count as its changes until it saves or resets the menu. A built-in menu that its administrator had deleted stays hidden: `ScopeIamKeysToWorkspaces` turns it into a hidden override.
- Keys of permissions, menus and choices are unique per workspace instead of across all workspaces.
- Left out, compared with the template: `NavigationOverride.RoleNames` is stored but not offered, because roles already decide through their permissions. Adding a menu for a page that has a built-in one makes a second link instead of changing the built-in one.

### Phase 5: workspace provisioning and administrator access (merged, #137)
How it works is described in [module-rollout.md](module-rollout.md), with the differences from the template.
- `IWorkspaceAdministratorAccess`, `WorkspaceAdministratorAccess` and `WorkspaceAdministratorAccessWorker` are ported. They also create the job roles of the enabled modules' templates. `TenantWorkspaceProvisioner` is not ported: activation and the administrator invitation already do its work.
- `TenantRoleProvisioner` creates only Member and Tenant Administrator. New workspaces no longer get the unused System Administrator role.
- Enabling a module checks the manifest, the definition and the dependencies, and renews an expired assignment. The operator first sees which roles gain what. A module that another enabled module needs cannot be removed.
- Existing workspaces keep their roles as they are. They gain only the roles they never had, which nobody holds until an administrator gives them out. `LinkRemainingRolesToTemplates` links the job roles that were created without a template after phase 3, with version 0.
- Administrators apply role templates from the Roles page, which says when a template has permissions a role lacks (D6).
- Tenant Administrator now gains only permissions of modules the workspace has. Administrators who already hold others keep them; they have no effect while the module is off.

### Phase 6: Control Panel (merged, #138)

How it works is described in [module-rollout.md](module-rollout.md), with the differences from the template. The migration gives the new permissions to existing staff according to their profile.
- Port the Modules and Module Catalogue pages and the `ModulesController`.
- Replace the hard-coded list in `TenantModulesDialog` with the module definitions, showing dependencies and expiry.
- Add the platform permissions for viewing and managing modules to the matching platform staff profiles.

### Phase 7: tests and documentation (built)

Where each point is tested:

| Point | Test |
|---|---|
| Each module that is off refuses its API with 403 and hides its menus, with the modules that need it, and nothing else changes. Both for a removed and an expired module. | `ModuleSwitchOffTests_PostgreSql` |
| A Teller takes repayments only while Loans is on, without anyone applying the role again | `ModuleSwitchOffTests_PostgreSql` |
| The upgrade from before modules keeps what everyone could do | `AdministratorMoveMigrationTests_PostgreSql`, and a run against the demo database backup |
| Accounts link to employees and members only while that module is on (D3) | `LinkedAccountModuleTests` |
| Roles, templates and administrators when modules change | `ModuleRolloutTests_PostgreSql`, `RoleTemplateApplicationTests_PostgreSql`, `ModuleManagementTests_PostgreSql` |
| Role templates use permissions that exist, and keep duties apart | `RoleTemplateSeedTests_PostgreSql`; the pairs are in `SeparatedDuties` |
| The preparer is refused (D8) | `MemberApprovalIndependenceTests`, `GuarantorReservationTests` (loan approval), `DisburseLoanIndependenceTests`, `PostCheckoffBatchIndependenceTests`, `JournalApprovalTests`, `ApproveOpeningBalanceBatchTests`, `SavingsLedgerPostingTests` (dividends, savings interest), `Phase2PersistenceTests` (payroll) |

The template's tests map to `PermissionAuthorizationHandlerTests`, `ModuleDependencyGraphTests` and `NavigationRulesTests` (hierarchy and visibility), `ModuleDataModelTests` (lifecycle), `ModuleRolloutTests_PostgreSql`, and `ModulePolicyTests_PostgreSql` with `WorkspaceMenusAndPermissionsTests_PostgreSql` (policy matrix). Its tests of menu audiences by role are not ported, because LlanSacco's menus follow permissions only.

Original scope:
- Port the template's tests and adapt them to LlanSacco modules:
  - `PermissionAuthorizationHandlerTests`, `ModuleHierarchyTests`, `ModuleLifecycleTests`, `MenuVisibilityTests`;
  - `ModuleRolloutTests`, `ModulePolicyMatrixTests`.
- Add LlanSacco tests:
  - for each module, a disabled module hides its menus and refuses its API with 403;
  - Banking stops when Accounting or Membership is removed;
  - an expired module stops;
  - the existing-workspace migration keeps every current user's access (run it against a copy of the demo data);
  - Checkoff stops when Loans is removed.
  - Every SACCO role template uses only existing permissions of its module and dependencies, plus its optional permissions under D6a B.
  - No template holds both halves of a maker-checker pair, counting its optional permissions. The pairs:
    - `members.create` / `members.approve`
    - `applications.create` / `applications.approve`
    - `applications.approve` / `applications.disburse`
    - `transactions.create` / `transactions.approve`
    - `transactions.create` / `transactions.approve.senior`
    - `transactions.reverse` / `transactions.approve` and `transactions.approve.senior`
    - `transactions.create` and `transactions.reverse` / `journal-approval-policy.manage`
    - `banking-transactions.reverse` / `banking-transactions.reverse.approve`
    - `loans-transactions.reverse` / `loans-transactions.reverse.approve`
    - `checkoff.reverse` / `checkoff.reverse.approve`
    - `opening-balances.prepare` / `opening-balances.approve`
    - `checkoff.prepare` / `checkoff.post`
    - `dividends.manage` / `dividends.approve`
    - `hr.payroll.run` / `hr.payroll.close`
    - `employees.create` or `employees.edit` / `hr.payroll.run`
  - The pairs live in one list in the test, so adding a pair is one line.
  - Each D8 approval refuses the preparer.
  - With Loans off, a Teller cannot record repayments. After switching Loans back on, the Teller can again, without anyone re-applying the role.
  - Applying a template to an existing role only adds permissions.
- Update the existing tests that assume System Administrator passes everything, or that menus need only `core`, and say why in each PR.
- Add `docs/architecture/module-rollout.md` for LlanSacco, link it from `AGENTS.md`, and record any deviation from the template there.

## After this plan

- **IAM's code still depends on HR and Membership types** (`AppUser`, sign-in and employee access). It works with both modules off, so this is a matter of code structure. `ContextDependencyTests.Iam_Does_Not_Depend_On_Product_Features` stays skipped until it is done.
- **Nine appendix permissions do not exist yet** (see phase 2). They come with the [journal controls programme](journal-controls-programme.md) and the reversal work, which also add them to their templates.
- **High-risk member applications** need a workflow that sends them to Compliance (D6).

## Verification before each merge

Run the repository's CI checks locally:
- the build;
- unit, architecture and integration tests;
- `scripts/check-package-policy.ps1`.

From phase 3 on, also sign in on the local stack as:
- a platform operator;
- a workspace administrator;
- a teller-type user.

Then confirm their menus and the API for each case:
- every module on;
- Banking off;
- an expired module.

## Risks

- **Optional permissions widening a role unexpectedly.** Enabling a module adds its optional permissions to existing template roles. Mitigation: the Control Panel's module dialog lists the roles that will gain permissions before the operator confirms.
- **Role templates granting too much.** A wrong draft gives staff access they should not have. Mitigation: review the appendix against SACCO practice, the segregation tests, and no automatic application to existing workspaces.

- **Administrators losing access on deployment (D2).** Mitigation: the phase 3 migration, the log-only period, and the phase 7 migration test against real-shaped data.
- **Wrong dependencies.** A module could end up switched off because of a dependency that isn't real. Mitigation: the dependency check in phase 2, and the "would be refused" log in phase 3.
- **Size.** In the template, the module system is about 84 source files (about 3,100 lines), plus migrations and about 790 lines of tests. LlanSacco needs most of it, plus its data migration. Expect ten pull requests:
  - one in StarterTemplate (D6a);
  - two LlanSacco preparation PRs (D8, and D7's Banking → Loans references);
  - seven phases.
- **Data clean slate later.** LlanSacco keeps one demo tenant until it is verified. The data migration must handle that tenant correctly, and also any further tenants created before the move.

## Template sources

Paths in `E:\Repos\StarterTemplate`:
- Entities: `src/Backend/Domain/ST.Domain/Features/ControlPlane/Modules/Entities/`.
- Registries: `src/Shared/ST.SharedKernel/Features/ControlPlane/Modules/DeployedModuleManifest.cs`, `src/Backend/Application/ST.Application/Features/ControlPlane/Modules/`.
- Policy: `src/Backend/Infrastructure/ST.Infrastructure/Features/ControlPlane/Modules/EffectiveModulePolicy.cs`.
- Enforcement: `src/Backend/Api/ST.Api/Common/Authorization/PermissionAuthorizationHandler.cs`, `src/Backend/Api/ST.Api/Middleware/ModuleAvailabilityMiddleware.cs`.
- Administrator access: `src/Backend/Infrastructure/ST.Infrastructure/Features/ControlPlane/Provisioning/`, `src/Backend/Application/ST.Application/Features/IAM/Users/RoleAccessRules.cs`, `src/Backend/Infrastructure/ST.Infrastructure/Features/IAM/Authorization/IamDelegation.cs`.
- Seeds: `src/Backend/Persistence/ST.Persistence/Features/ControlPlane/EntityConfigurations/ModuleCatalogueSeed.cs`, `ModuleDefinitionConfiguration.cs`.
- Control Panel: `src/Backend/Api/ST.Api/Features/ControlPlane/Modules/Controllers/ModulesController.cs`, `src/Frontend/Web/ST.UI.Blazor/Features/ControlPlane/Modules/Pages/`.
- Docs: `docs/architecture/module-rollout.md`.
- Tests: `tests/ST.Tests.Unit/` (module, menu and authorization tests), `tests/ST.Tests.Integration/ControlPlane/ModuleRolloutTests.cs`, `ModulePolicyMatrixTests.cs`.

## Appendix: SACCO role templates

Agreed draft, to be seeded in phase 2. Permissions are LlanSacco's existing keys.

How to read the table:
- **Owner module:** the module the template belongs to. Its required permissions come from that module and its dependencies.
- **Optional:** used only while their module is enabled (D6a).
- **Checks:** where the role approves someone else's work. D8 makes sure that someone is never the approver themself.

Prefix → module, for the less obvious keys:
- `checkoff.` → `checkoff`
- `opening-balances.` → `cutover`
- `dividends.`, `banking-`, `teller-tills.`, `vault-transfers.` → `banking`
- `products.`, `applications.`, `collections.`, `repayments.`, `loans-transactions.` → `loans`
- `departments.`, `employees.`, `hr.payroll.` → `hr`
- `transactions.`, `gl-mappings.`, `accounting-integrations.`, `financial-years.`, `journal-approval-policy.` → `accounting`
- `branches.` → `core` (Shared context; see the [journal controls programme](journal-controls-programme.md), phase 1)

| Role | Owner module | Permissions | Optional | Checks |
|---|---|---|---|---|
| Tenant Administrator (`iam-administrator`) | `iam` | Every available workspace permission (template behaviour). Exempt from the segregation test. Give it only to the administrator. | — | — |
| Employee | `core` | None: signs in and sees the dashboard. | — | — |
| Membership Officer | `membership` | `members.view`, `members.create`, `members.edit` | — | — |
| Branch Manager | `banking` | `members.view`, `members.approve`, `banking-accounts.view`, `banking-products.view`, `teller-tills.manage`, `vault-transfers.create`, `transactions.view`, `branches.view`, `banking-transactions.reverse.approve` | `applications.view`, `collections.view` | Approves standard member applications and banking reversals. |
| Compliance Officer | `membership` | `members.view` | `banking-accounts.view`, `applications.view`, `transactions.view` | Read access now. Escalated approvals come with the follow-up workflow. |
| Teller | `banking` | `members.view`, `banking-accounts.view`, `banking-transactions.post`, `banking-transactions.reverse` | `repayments.create` | — |
| FOSA Officer | `banking` | `members.view`, `banking-products.view`, `banking-accounts.view`, `banking-accounts.open`, `banking-transactions.post`, `banking-transactions.reverse` | — | — |
| Operations Manager | `banking` | `members.view`, `banking-products.view`, `banking-products.manage`, `banking-accounts.view`, `teller-tills.manage`, `banking-transactions.reverse.approve` | `products.view`, `products.manage` | Approves banking reversals. |
| Credit Officer | `loans` | `members.view`, `products.view`, `applications.view`, `applications.create`, `collections.view`, `banking-accounts.view` | — | — |
| Credit Committee | `loans` | `members.view`, `products.view`, `applications.view`, `applications.approve` | — | Approves loans. |
| Loan Disbursement Officer | `loans` | `applications.view`, `applications.disburse`, `banking-accounts.view`, `loans-transactions.reverse` | — | Releases approved loans (never their own approval). |
| Collections Officer | `loans` | `members.view`, `applications.view`, `collections.view`, `collections.manage`, `repayments.create`, `loans-transactions.reverse` | — | — |
| Accountant | `accounting` | `transactions.view`, `transactions.create`, `gl-mappings.view`, `gl-mappings.manage`, `accounting-integrations.view`, `accounting-integrations.retry`, `transactions.reverse` | `checkoff.view`, `checkoff.prepare`, `checkoff.reverse`, `opening-balances.view`, `opening-balances.prepare`, `dividends.view`, `dividends.manage` | — |
| Finance Manager (new) | `accounting` | `transactions.view`, `transactions.approve`, `transactions.approve.senior`, `journal-approval-policy.manage`, `financial-years.close`, `gl-mappings.view`, `accounting-integrations.view`, `branches.view` | `opening-balances.view`, `opening-balances.approve`, `checkoff.view`, `checkoff.post`, `checkoff.reverse.approve`, `loans-transactions.reverse.approve`, `dividends.view`, `hr.payroll.view` | Approves journals (senior tier) and opening balances, sets journal approval limits, posts checkoff, approves loan and checkoff reversals, closes the year. |
| Treasurer | `banking` | `transactions.view`, `dividends.view`, `banking-accounts.view` | `applications.view`, `collections.view`, `checkoff.view` | Board oversight, read-only. |
| Board Member | `banking` | `dividends.view`, `dividends.approve`, `transactions.view` | `applications.view` | Approves dividends. |
| Auditor | `accounting` | `transactions.view`, `gl-mappings.view`, `accounting-integrations.view`, `branches.view` | `members.view`, `banking-products.view`, `banking-accounts.view`, `dividends.view`, `products.view`, `applications.view`, `collections.view`, `checkoff.view`, `opening-balances.view`, `employees.view`, `hr.payroll.view` | Read-only everywhere. |
| HR Officer (new) | `hr` | `departments.view`, `departments.create`, `departments.edit`, `departments.delete`, `employees.view`, `employees.create`, `employees.edit`, `employees.delete` | — | — |
| Payroll Officer (new) | `hr` | `employees.view`, `hr.payroll.view`, `hr.payroll.run` | — | — |
| Payroll Approver (new) | `hr` | `employees.view`, `hr.payroll.view`, `hr.payroll.close`, `hr.payroll.settings` | — | Approves and closes payroll. |

Where salary payments go: paying salaries and posting them to the ledger stay in Accounting. The Accountant records them, and the Finance Manager approves.

Out of scope here, to follow:
- **Compliance escalation.** Route high-risk member applications to Compliance instead of the branch: politically exposed persons, watch-list or sanctions hits, corporate members.
- **Member portal.** Members see and act on their own savings, shares, loans and profile. The Member role exists; the only self-service today is guarantees.
- **Employee self-service.** Own payslips and leave. LlanSacco has no permission for this yet.
