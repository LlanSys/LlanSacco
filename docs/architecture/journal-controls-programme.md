# Journal controls programme

Status: agreed 2026-12-12. Phase 1 built 2026-12-13, phase 2 built 2026-12-20, phase 3 built 2026-12-22, phases 4, 5 and 6 built 2026-12-23, phase 7 built 2026-12-25, phase 8 built 2026-12-26.

| Phase | Scope | Status |
|---|---|---|
| 1 | Branches (Shared) | Built (LlanSys/LlanSacco#114) |
| 2 | Withdrawing a submitted journal | Built (LlanSys/LlanSacco#141) |
| 3 | Reversing manual journals | Built (LlanSys/LlanSacco#149) |
| 4 | Approval policy and limits | Built (LlanSys/LlanSacco#151) |
| 5 | Reversals in Banking (savings, deposits, shares, FOSA) | Built (LlanSys/LlanSacco#152) |
| 6 | Reversals in Loans | Built (LlanSys/LlanSacco#153) |
| 7 | Making checkoff work (added) | Built (LlanSys/LlanSacco#154) |
| 8 | Reversals in CheckOff | Built (LlanSys/LlanSacco#157) |

Update this table, and the phase's own section, in each phase's PR.

## Why

LlanSys/LlanSacco#105 and #106 gave manual journals an independent approver. Whoever prepares a journal cannot post it, approval re-checks the year lock, and two reviewers acting at once cannot both succeed. A rejected journal keeps its reference, and its correction is linked through `SupersedesJournalId`. Preparers follow their journals at `/accounting/journals/mine`.

What a production SACCO ledger still needs:
- **Withdrawal.** A preparer who spots a mistake can recall a journal, instead of asking an approver to reject it.
- **Reversals.** A posted journal is never edited. It is corrected by a linked reversal that goes through approval. This also applies to system postings, such as deposits, disbursements and checkoff, which only the area that owns the money movement may reverse.
- **Approval limits.** Board-approved bands by amount, a senior tier, per-user ceilings and branch scope, so large journals need more authority.

Nothing here is deferred because it is large. If a phase finds a missing prerequisite, add it to this document and build it in that phase or the next one.

## Decisions (product owner, 2026-12-12)

1. **Branches live in the Shared context.** Staff are linked to branches by IAM user ID, so branch scope works with HR switched off (D3 of the [module-system adoption plan](module-system-adoption-plan.md)).
2. **System-posting reversals are included**, built in Banking, Loans and CheckOff.
3. **Amount bands are set by each SACCO**, starting from the default seeded for every workspace (phase 4).
4. **Above the standard band, a senior approver is required.** A senior approver holds `transactions.approve.senior` or has a per-user ceiling covering the amount. Two standard approvers are not enough.
5. **Reversing needs its own permission**, `transactions.reverse`, held by the Accountant and not by every user with `transactions.create`.

## What was found in the code

- **There are no branches.** There is no branch entity and no staff assignment. `JournalLine.BranchId` and `LoanApplication.BranchId` are bare GUIDs, and the journal entry page has no branch picker.
- **There are no reversals.** (As found on 2026-12-12; phases 3, 5, 6 and 8 added them.) Banking, Loans and CheckOff have none. `JournalStatus.Reversed` exists but is never set.
- **Ledger balances count `Posted` journals only** (`AccountRepository.GetAccountBalancesAsync`). A reversed original must therefore **stay `Posted`**. Setting it to `Reversed` would drop it from the books, and the reversal would then double the correction. "Reversed" is worked out from the link between the two journals.
- **The application layer cannot ask whether an actor holds a permission.** Permissions are checked only at the API (`RequirePermission`), and `LiveAuthorityMiddleware` re-reads authority on each request. Senior checks need an IAM-owned contract (phase 4).
- **System postings are built in:**
  - `Banking/Savings/SavingsJournals`: Deposit, Withdrawal, InterestAccrued, InterestAdjusted, InterestPaid.
  - `Banking/Deposits/DepositJournals`: Deposit, Withdrawal, InterestChanged, InterestPaid.
  - `Banking/Shares/ShareJournals`: Purchase.
  - `Banking/FOSA/FosaJournals`: Cash, Bank, TillVariance.
  - `Banking/Dividends/DividendJournals`: Approved, Paid, Reserved.
  - `Loans/LoanJournals`: Disbursement, Repayment, Recovery.
  - CheckOff: `PostCheckoffBatch`.

## What to reuse

- `IJournalRepository.TryReviewAsync`: a status change in one statement, made only while the journal is pending.
- `ILedgerService.SubmitJournalAsync`, `LedgerService.BooksLocked`, and the posting lock (`LedgerLockRepository.HoldForPostingAsync`).
- `Journal.SupersedesJournalId` and the "Correct and resubmit" action on `MySubmittedJournals.razor`.
- `LedgerLocks.FindProblemsAsync`, for anything that should block locking a year.
- `IWorkspaceSetup` for per-workspace defaults. `WorkspaceSetupJob` runs it for every active workspace every five minutes, so it must be repeatable.
- `PermissionSeed` and `MenuItemSeed`, each change with an IAM migration in `Migrations/IamPostgreSqlDB`.
- `PendingJournals.razor` and `MySubmittedJournals.razor` as the pattern for list pages.

## Rules for every phase

- **Segregation of duties.** Whoever prepares an item never approves it, at any step. Compare actor IDs with `StringComparison.OrdinalIgnoreCase`. Refuse with `AppError.Forbidden`.
- **One winner.** Every status change is conditional: an update that applies only from the expected status, or a row lock where approvals accumulate. Concurrent actions cannot both succeed, and the loser gets Conflict.
- **Locked years.** Every posting date is checked against the year lock when it is posted, not only when it is entered.
- **Corrections, not edits.** Posted journals and posted member transactions are never edited or deleted. They are corrected by reversals.
- **References.** References are unique. The reference of a rejected or withdrawn journal is never reused.
- **Context boundaries.** Each context uses only its own persistence. Other contexts are reached through their contracts (`AGENTS.md`). Accounting stays free of SACCO rules.
- **Permissions and menus.** New permissions go in `PermissionSeed`, and new pages in `MenuItemSeed`, each with an IAM migration. The role-template appendix of the [module-system adoption plan](module-system-adoption-plan.md) already lists this programme's permissions, and its segregation list already has the new pairs. Change both in the same PR if a phase's design changes them.
- **Tests.** Unit tests, plus integration tests against PostgreSQL (Testcontainers). A concurrency test is checked by removing its guard once and showing that it fails.
- **Before the PR.** Build the API and the UI. Run the unit, architecture and integration tests. Run `scripts/Format-Code.ps1` on the changed files. Check the pages in the browser. List all of this in the PR body.
- **One PR per phase**, each leaving `main` working.

## Phase 1: Branches (Shared context)

Status: built. The design below is what was built; points that differ from the original plan are marked **Changed** or **Added**.

**Model** (`Features/Shared/Branches` in every layer):
- `Branch`: `Code` (unique per workspace, stored upper-case; letters, digits and hyphens), `Name`, `IsHeadOffice`, `IsActive`. Retired by deactivation, never deleted. A partial unique index (`IX_Branches_TenantId_HeadOffice`) keeps exactly one head office per workspace.
- The head office cannot be deactivated, and an inactive branch cannot become the head office. `MakeHeadOfficeCommand` moves the flag in one transaction (old flag cleared first, because PostgreSQL checks the unique index per statement). Two concurrent moves leave one head office; the loser gets Conflict.
- `StaffBranchAssignment`: `UserId` (the IAM user ID, an identity reference only), `BranchId`, `IsPrimary`. One live assignment per user and branch, and at most one primary per user, both by partial unique indexes that ignore removed rows. Removal is a soft delete. A user's first branch becomes their primary one.
- **Added:** `StaffBranchAssignmentChange`, an append-only record of each change (`Assigned`, `Unassigned`, `MadePrimary`, `NoLongerPrimary`), with who and when. Branch create, edit, deactivate and reactivate rely on the audit columns.
- **Added:** nobody changes their own branch assignments (Forbidden), because phase 4's branch scope decides which journals someone may approve. Only staff accounts of the workspace can be assigned, and only to active branches.

**Contract** `IBranchDirectory` (`Features/Shared/Branches/Contracts/Interfaces`):
- list active branches;
- whether a branch exists and is active, and which of a set of branches are unknown or inactive;
- the branches a user is assigned to;
- the head office;
- **Added:** the given branches by id, active or not (for naming journal lines).

Every other context uses this contract and never the Shared persistence. `ContextDependencyTests.Branch_Data_Is_Reached_Only_Through_The_Branch_Directory` enforces it, with a boundary probe.

**Prerequisites found and built in this phase:**
- `IStaffUserDirectory` (IAM, `Features/IAM/Users/Contracts/Interfaces`): whether a user ID is a staff account of the current workspace. Shared needs it to refuse assignments to member accounts or unknown IDs. It also names the people in the assignment history, including accounts deleted since.
- `IWriteConflicts` (`LS.Domain.Shared.Contracts.Common`, implemented by `PostgresWriteConflicts`): recognises a save refused by a unique index or a row-version check, so a handler that lost a race answers Conflict.

**Defaults.** `BranchesSetup` (an `IWorkspaceSetup`) creates a "Head Office" branch (code `HQ`) in every workspace that has no branches, and leaves existing branches alone, including a renamed head office.

**Permissions.** `branches.view` and `branches.manage`, in a new `branches` permission resource in the Shared context (IAM migration `SeedBranchPermissions`).
- **Changed:** role grants are not seeded. LlanSacco seeds no role-permission assignments; each workspace's administrators set them, and the System Administrator holds every permission. The Branch Manager, Finance Manager and Auditor grants in the role-template appendix arrive with phase 2 of the [module-system adoption plan](module-system-adoption-plan.md), which seeds the role templates. The Finance Manager role does not exist yet.

**API and pages:**
- `api/v1/shared/branches`: list (`branches.view`); create, edit, deactivate, reactivate and make head office (`branches.manage`); a staff user's branches and history (`branches.view`); assign, remove and make primary (`branches.manage`).
- `/admin/branches` (menu: Admin → Branches, `branches.view`).
- **Changed:** there is no staff user page. The IAM users list has a "Branches" row action for staff accounts, opening a dialog that calls the Shared endpoints. IAM itself holds nothing about branches.

**Journal entry.**
- An optional branch picker on each journal line, fed by `GET finance/journal-branches` (`transactions.create`), so preparers need no branch permission.
- `LedgerService` refuses unknown or inactive branches when a journal is submitted or posted, so system postings with a branch are checked too. **Added:** `ApproveJournalCommand` checks again, so a journal whose branch was deactivated while it waited is not posted.
- **Added:** `DisburseLoanCommand` and `ProcessRepaymentCommand` check their `BranchId` before queuing the posting, so an inactive branch is refused at the source instead of failing in Accounting.
- **Added:** Journal Approvals and My Submitted Journals show each line's branch, and "Correct and resubmit" keeps it.
- Existing `JournalLine.BranchId` values that point to no branch are left as they are; posted history is not changed.

**Tests:**
- tenant isolation, including codes reused across workspaces and another workspace's branch refused on a journal line;
- one head office per workspace (index), moving it, and two concurrent moves (checked by removing the index once: both tests failed);
- the default is created for a new workspace, once, and a renamed head office is kept;
- deactivated or unknown branches are refused on new journal lines and at approval;
- assignment audit, soft delete, self-assignment and member accounts refused;
- Shared persistence boundary (architecture test and probe).

## Phase 2: Withdrawing a submitted journal

Status: built. Points settled while building are marked **Decided** or **Added**.

- **New status.** `JournalStatus.Withdrawn = 6`, a final state.
- **`WithdrawJournalCommand(JournalId, Reason)`**, at `POST /finance/journals/{id}/withdraw` (`transactions.create`):
  - only the preparer may withdraw (Forbidden otherwise);
  - only while the journal is `PendingApproval` (Conflict otherwise);
  - a reason of up to 500 characters is required;
  - **Decided:** it records `WithdrawnAt` and `WithdrawalReason` in their own columns (Accounting migration `AddJournalWithdrawal`). The review columns stay empty, so `ReviewedBy` still means that someone else reviewed the journal, which phase 3 relies on. There is no "withdrawn by" column, because only the preparer (`CreatedBy`) can withdraw;
  - `IJournalRepository.TryWithdrawAsync` changes the status in one statement with the same condition as `TryReviewAsync`. **Decided:** it is a separate method, because it fills different columns.
- **Effects:**
  - The journal leaves the approval queue and no longer blocks locking a year (`LedgerLocks`).
  - **Added:** withdrawing is allowed when the journal's year is already locked, because nothing is posted. A journal stuck in a locked year can so be cleared.
  - "My Submitted Journals" shows it as Withdrawn, with the reason.
  - "Correct and resubmit", and the `SupersedesJournalId` check in `LedgerService`, accept `Withdrawn` as well as `Rejected`.
  - Its reference is used up.
- **Pages.** A Withdraw action on the user's own pending journals, with a reason prompt. The list's "Reviewed" and "Rejection Reason" columns became "Closed" and "Reason", for both outcomes.
- **Tests:**
  - another user cannot withdraw;
  - a withdrawal and an approval at the same moment: only one succeeds, whichever is first. The test holds the first change uncommitted until the second waits for it; with the pending condition removed, both cases failed;
  - a withdrawn journal no longer blocks the year lock, and a journal in a locked year can be withdrawn;
  - correcting a withdrawn journal, once;
  - its reference cannot be submitted again;
  - the reason is required and limited to 500 characters.

## Phase 3: Reversing manual journals (Accounting)

- **Permission.** `transactions.reverse`.
  - **Decided:** the Accountant template gains it (version 2). Roles already in use get it when an administrator reapplies the template. **Added:** the IAM migration gives it to every workspace's administrators, who could not pass it on otherwise. The upgrade leaves out a template that an operator has given an approval permission.
  - **Decided:** staff who can reverse but not create journals can see and withdraw their own submissions. `RequirePermission` therefore accepts several permissions, any one of which is enough.
- **`ReverseJournalCommand(JournalId, ReferenceNumber, TransactionDate, Reason)`**, at `POST /finance/journals/{id}/reverse`:
  - The original must be `Posted` and entered by staff. Today that means `ReviewedBy` is set. Phase 4 changes it to "has at least one `JournalApproval`".
  - System postings are refused with a message naming the area that owns them. **Added:** each journal records the module that posted it (`SourceModule`), which `JournalPostingRequestedIntegrationEvent` now carries. The migration fills it in for existing postings whose reference or description is one Banking or Loans writes. A posting it cannot place is refused with a general message.
  - **Decided:** a reversal and an opening balance cannot be reversed. To undo a reversal, enter the original journal again.
  - **Decided:** a reversal may use a branch that has been deactivated since the original was posted, because it must go back to the same branch.
  - It builds a journal with the same lines, debits and credits swapped, and `ReversalOfJournalId` set. The reference defaults to `<original>-REV` and must be unique. The description says "Reversal of <reference>: <reason>".
  - The date defaults to today. A date inside a locked year is refused. Reversing into the original's own date is allowed only while that year is open. **Decided:** a date before the original's is refused.
  - It is submitted as `PendingApproval` through `ILedgerService.SubmitReversalAsync`, so it goes through approval, and limits once phase 4 exists. The reverser can never approve it.
- **Persistence:**
  - `Journal.ReversalOfJournalId`, a self-referencing foreign key (`OnDelete Restrict`);
  - a unique index on `(TenantId, ReversalOfJournalId)`, filtered to exclude rejected and withdrawn reversals. A journal therefore has at most one reversal pending or posted, and a refused reversal can be tried again. **Decided:** that is done with Reverse on the original, not "Correct and resubmit", and the suggested reference becomes `-REV2`, `-REV3` and so on;
  - one Accounting migration.
- **The original stays `Posted`.** "Reversed by …" is worked out from the link. **Decided:** `JournalStatus.Reversed` is removed, and the migration stops if any journal has it.
- **Journals register.** A new page at `/accounting/journals` (`transactions.view`), with a menu entry:
  - posted journals, paged on the server (`GlobalTablePager`);
  - filters for date range, reference or description, kind (manual, system, opening, reversal) and branch, closed branches included. **Added:** the seeded opening journal `OB-001` is now marked as an opening journal, so it is listed as one. **Added:** staff journals posted before approvals existed have no approver. They are listed as manual but cannot be reversed;
  - **Added:** it names preparers and approvers through a new Shared contract, `IActorNames`, because Accounting may not depend on IAM;
  - each journal can be opened to see its lines, preparer, approvers, "Reversal of" and "Reversed by";
  - a Reverse action, with a dialog for the reference, date and reason, shown with `transactions.reverse`;
  - **Added:** the journal pages show dates and times on Kenya's clock (`ToKenyaTime`), like the date filters and the reports. They followed the server's clock, so a journal posted after midnight in Kenya showed the day before.
- **Tests:**
  - reversing a system posting is refused;
  - a second reversal is refused while one is pending or posted, and allowed after one is rejected;
  - after the reversal is approved, every balance and report returns to its previous figures;
  - a reversal into a locked year is refused;
  - the reverser cannot approve the reversal;
  - two people reversing at the same moment: only one succeeds;
  - a journal of a closed branch can be reversed;
  - what the migrations do with existing journals and a changed Accountant template;
  - the register's paging and filters.

## Phase 4: Approval policy and limits

Status: built. Points settled with the product owner are marked **Decided**; points that differ from the original plan are marked **Changed** or **Added**.

**Decided (2026-12-22):**
1. Existing workspaces get the default limits at the upgrade. Their administrators get both permissions from the IAM migration; other roles get them when their template is reapplied (Finance Manager, version 2). The policy page warns when too few people can approve a band.
2. A journal already waiting at the upgrade keeps the earlier rule: one approval, none of them senior.
3. A change of policy takes effect at once, needs a reason and stays in the history. It needs no second person.
4. Nobody can grant a ceiling to themselves, and a ceiling never counts in the top band.
5. The branch rule also covers rejecting. Head office staff can review a journal of any branch.
6. `transactions.approve.senior` alone is enough to open and approve journals.
7. No role template can combine `journal-approval-policy.manage` with `transactions.create` or `transactions.reverse`.

**Known limit.** Splitting a large journal into smaller ones to stay under a band is not detected.

**Permissions:**
- `transactions.approve.senior`, which counts as a senior approval;
- `journal-approval-policy.manage`, to change the policy and the ceilings.

**Permission contract.** **Changed:** Accounting may not depend on IAM, so it asks through `IActorPermissions` in Shared, as it does for names through `IActorNames`. Shared passes the question to IAM's `IStaffPermissions`, implemented in Infrastructure on the same live-authority path as `LiveAuthorityMiddleware` (`LiveAuthority`: roles and direct grants, usable staff accounts, current workspace). **Added:** it also lists who holds a permission, for the policy page.

**Model (Accounting):**
- `JournalApprovalPolicyVersion`: `Version`, `EffectiveFrom`, `Reason`, `CreatedBy`, `BranchScoped`. Never edited: a change creates a new version, and the newest version in effect applies.
- `JournalApprovalBand` (belongs to a version): `UpTo` (null for the top band), `RequiredApprovals`, `RequiredSeniorApprovals`. Bands are ordered and cover every amount. A policy has at most 10 bands, and a band at most 5 approvals. Validation refuses gaps and overlaps, and refuses `RequiredSeniorApprovals > RequiredApprovals`.
- `ApproverCeiling`: `UserId`, `MaxAmount`, `Reason`, `EffectiveFrom`, `RevokedAt`, `RevokedBy`. While in effect, it lets a standard approver count as senior for journals up to `MaxAmount`. It may not exceed the upper limit of the highest band below the top one. Every grant and revocation is kept.
- Per-journal snapshot, taken on submission: `ApprovalPolicyVersionId`, `RequiredApprovals`, `RequiredSeniorApprovals`. The amount is the total debit. A later change of policy never changes a pending journal.
- `JournalApproval`: `JournalId`, `ApproverId`, `CountedAsSenior`, `ApprovedAt`. Unique on `(JournalId, ApproverId)`. **Added:** the migration copies the approval of every staff journal already posted into this table, because reversing a journal and naming its approvers now read it.

**Default policy.** Seeded for every workspace by an `IWorkspaceSetup`; each SACCO then sets its own:

| Band | Amount (KES) | Approvals | Of which senior |
|---|---|---|---|
| Standard | up to 100,000 | 1 | 0 |
| Elevated | above 100,000, up to 500,000 | 1 | 1 |
| High Value | above 500,000 | 2 | 1 |

`BranchScoped` is off by default.

Two people changing the policy at once cannot both succeed: a change names the version it started from, and the loser gets Conflict.

**Approving.** `ApproveJournalCommand` becomes one step of possibly several. Inside the transaction it:
- takes a row lock on the journal (`SELECT … FOR UPDATE`, as an `IJournalRepository` method);
- refuses the preparer, and anyone who has already approved this journal (Forbidden);
- when `BranchScoped` is on, refuses an approver who is not assigned to every branch on the journal's lines. A journal with lines in several branches, in the head office, or with a line that has no branch, needs an approver assigned to the head office;
- works out whether this approval counts as senior, from `transactions.approve.senior` or a ceiling in effect that covers the amount;
- when the journal still needs a senior approval and this one isn't senior, refuses it unless a non-senior place remains;
- records the `JournalApproval`;
- posts the journal only when both counts are met, re-checking the year lock at that moment;
- otherwise returns "approval recorded, n of m".

`RejectJournalCommand` may be used by any eligible approver at any step. It ends the journal as `Rejected` and keeps the approvals already recorded. Phase 2's withdrawal stays allowed until the journal is posted.

**Applies to** manual journals, corrections and reversals. System postings are not affected.

**Added:** the local seeder now removes only sign-ins an earlier seed made. It used to delete every sign-in created in the app, including the second approver needed to try these limits.

**Pages:**
- **Approval Policy** (`journal-approval-policy.manage`): the current version and its history, a band editor (saving creates a new version with a reason), branch scope, and the ceilings with grant, revoke and history;
- **Journal Approvals:** progress ("1 of 2, senior needed"), and the approvers so far;
- **My Submitted Journals:** the same progress.

**Tests:**
- each band's boundaries, including exactly 100,000 and 500,000;
- senior through the permission and through a ceiling;
- a ceiling below the amount does not count;
- a revoked ceiling does not count;
- two standard approvers refused in the High Value band;
- preparer, first approver and second approver must all differ;
- branch scope, including several branches and the head office;
- a policy change while a journal waits;
- two concurrent final approvals (checked by removing the row lock once);
- a reversal goes through limits;
- band validation;
- **Added:** what the migrations do with existing journals, administrators and a changed Finance Manager template.

## Phases 5 to 7: Reversals where the money moved

Common pattern. Each area that owns a posting reverses its own record, never Accounting:
- A **reversal request** records the original transaction, the reason and the preparer. A second user with the area's approval permission approves it. The preparer can never approve.
- On approval, in **one commit**, the area:
  - reverses its own record (member balance, account transaction, loan schedule);
  - publishes the offsetting `JournalPostingRequestedIntegrationEvent`, with no lines and the deterministic reference `<original reference>-REV`. Accounting swaps the lines of the original journal, links the two and posts it directly as a system posting. **Changed in phase 5:** the area used to send the swapped lines, but a mapping changed since then would have sent them to other accounts.
- **Year lock.** The reversal is dated today. If the original's year is locked, the reversal still posts today, in the open year. That is standard practice and needs no reopening. State this in each area's PR.
- **Once only.** A transaction can be reversed at most once (a unique link plus a status check). A reversal is never itself reversed; the original is entered again instead.
- **Permissions**, one pair per area, added to the role-template appendix:
  - Banking: `banking-transactions.reverse` and `banking-transactions.reverse.approve`;
  - Loans: `loans-transactions.reverse` and `loans-transactions.reverse.approve`;
  - CheckOff: `checkoff.reverse` and `checkoff.reverse.approve`.
- **Pages.** In each area: a Reverse action on the transaction, and a list of reversal requests to approve.

### Phase 5: Banking

Status: built. Points settled with the product owner are marked **Decided**; points that differ from the original plan are marked **Changed** or **Added**.

**Decided (2026-12-23):**
1. Money already spent is recovered first: a reversal never takes a savings or FOSA account below what it may hold, and there is no override.
2. Cash at the counter goes back through a till that is open today, by default the original one, which the approver chooses. Counts already made never change.
3. A reversal counts for interest and dividends from the original's own date, so the two together earn nothing. Once a run that is not cancelled exists for that year or a later one, it counts from today.
4. A payment reference can be used again once its transaction is reversed.
5. A share purchase can be reversed down to no shares at all, but not to a holding between zero and the product minimum.
6. One approver, with no limits by amount. Whoever recorded the transaction may ask for its reversal but not decide it.
7. Teller and FOSA Officer request; Branch Manager and Operations Manager approve (each template version 2). Administrators of existing workspaces get both permissions from the IAM migration; other roles get them when their template is reapplied.

**What is reversed, and when it is refused:**
- **Savings deposits**: if the balance would fall below zero or into locked funds. The product's minimum balance is not considered.
- **Savings withdrawals**: never refused for the balance. The fee is returned with the money, and an account the withdrawal closed opens again.
- **Fixed and recurring deposits and withdrawals**: only the latest transaction that still stands, and not once maturity interest has been paid. Interest is left as if the transaction had never happened, and interest given up by an early withdrawal is restored.
- **Share purchases**: if shares were transferred out since, or by decision 5.
- **Counter cash** (FOSA): if the member's account, with its overdraft, or the chosen till cannot cover it.
- **Cash between the bank and a vault**: if the vault cannot cover it.
- **Any transaction** whose journal is not in the ledger yet is posted first.

**Not reversible, and the page says why:**
- interest and dividends, which their own runs correct;
- transactions made by checkoff (`CHK:` references), which phase 8 reverses;
- cash between a vault and a till, share transfers and adjustments, which post nothing: the opposite move corrects them;
- **Changed:** till variances. The till's next count corrects them, whether or not the day is still open;
- opening balances and reversals.

**Model (Banking):** `BankingReversal` holds the request and its decision (Pending, Approved, Rejected, Withdrawn), with one pending or approved request per transaction. Each transaction table gains `ReversedAt` on the original and `ReversalOfId` on the reversal, unique, so the database allows only one. **Added:** `ParentTransactionId` links a fee or penalty to its withdrawal, and `InterestForfeited` keeps what an early withdrawal gave up; the migration fills both in for earlier records.

The checks run when the reversal is requested and again when it is approved. The balances, the linked transaction, the decision and the request to Accounting commit together. The journal is dated today, also when the original's year is locked.

**Permissions:** `banking-transactions.reverse` to request and to withdraw one's own request; `banking-transactions.reverse.approve` to approve or reject.

**Pages. Added:** Banking had no list of transactions, so both are new:
- **Transactions** (`/banking/transactions`, `banking-accounts.view`): everything recorded, by member, reference, kind and date, with the Reverse action;
- **Reversal Requests** (`/banking/reversals`, either permission): approvers see everyone's requests, others their own.

**Tests:** each kind of transaction with the ledger netting to zero, every refusal, the approver rules, three people approving at once, interest dates with and without a run, a locked year, and what the migrations do with earlier fees, administrators and changed templates.

### Phase 6: Loans

Status: built. Points settled with the product owner are marked **Decided**; points that differ from the original plan are marked **Changed** or **Added**.

**Decided (2026-12-23):**
1. Reversing a repayment that closed the loan, or a recovery, guarantees the loan again. If a guarantor has used the released savings, what is available is held and the request shows the shortfall. The member owes the money either way, so this never blocks the reversal.
2. After a reversed disbursement, the guarantors' savings stay held until their original expiry, ready for a corrected payout. **Changed:** the plan released them.
3. Any repayment that still stands can be reversed, not only the latest. Later ones keep their own split between interest and principal.
4. Savings returned to a guarantor earn interest from the date of the recovery, or from today if that year's interest has already been run.
5. A receipt number can be used again once its repayment is reversed. The new repayment's journal gets a reference of its own, because the ledger takes each reference once.
6. Loan Disbursement Officer and Collections Officer request (each template version 2); Finance Manager approves, as an optional permission (template version 3). One approver, with no limits by amount. Administrators of existing workspaces get both permissions from the IAM migration; other roles get them when their template is reapplied.

**What is reversed, and when it is refused:**
- **Repayments**: the exact principal, interest and penalty go back on the loan. A loan the repayment closed opens again with the status it had. Refused for a repayment made by checkoff (`CHK:` receipts), which phase 8 reverses.
- **Guarantor recoveries**: each guarantor gets their savings back, held again for the loan, and the principal goes back on the loan. Refused when Banking cannot match the original recovery.
- **Disbursements**: the schedule is cancelled, its instalments are kept, and the loan is `Approved` again. Refused while a repayment or recovery stands, a recovery or a change of guarantor is unfinished, or a collection case is open, and for loans brought in at cutover. **Added:** the next payout's journal reference is the loan number with a counter (`-2`, `-3`).
- **Any transaction** whose journal is not in the ledger yet is posted first.

**Banking goes first.** When guarantors are involved, approval sends an instruction to Banking (`Uncommit`, `Reinstate` or `ReverseRecovery`) through the existing reservation contract. The request shows "Waiting for Banking" and the loan is locked. When Banking confirms, the loan, the request and the offsetting journal change in one commit. If Banking refuses, nothing changes, the loan is unlocked, and the page says why. A message delivered twice has no further effect.

**Changed:** the plan restored the schedule and arrears on a reversed repayment. Repayments never change the schedule, so there is nothing to restore.

**Model (Loans):** `LoanReversal` holds the request and its decision (Pending, WaitingForBanking, Approved, Rejected, Withdrawn, Refused), with one live request per journal. `LoanRepayment` gains `ReversedAt` and `JournalReference`; `LoanRepaymentSchedule` gains `CancelledAt`; `LoanApplication` gains `PendingReversalId`, `StatusBeforeClosing` and `ReversedDisbursements`.

**Permissions:** `loans-transactions.reverse` to request and to withdraw one's own request; `loans-transactions.reverse.approve` to approve or reject.

**Pages. Added:**
- **Transactions** (`/loans/transactions`, `applications.view`): payouts, repayments and recoveries, with the Reverse action;
- **Reversal Requests** (`/loans/reversals`, either permission): approvers see everyone's requests, others their own;
- **Record Repayment** on Loan Applications (`repayments.create`). Repayments could be recorded only by checkoff or through the API.

**Added:** repayments are accepted on loans in arrears, which used to be refused.

**Known limits, unchanged by this phase:** nothing marks a loan defaulted, so a recovery can only start on a loan whose status was set outside the application. Nothing charges loan penalties, so no reversal has one to put back yet.

**Tests:** each kind with the ledger netting to zero, a shortfall, a refusal by Banking, the locked loan, repeated messages, the approver rules, people approving at once, a second payout, a reused receipt, an expired guarantee, a replaced guarantor, and what the migrations do with administrators and changed templates.

### Phase 7: Making checkoff work

Status: built. **Added (2026-12-23):** this phase was not in the original plan. Checkoff could not be used, so there was nothing to reverse:
- no page or API could add an employer or link a member to one;
- the upload ignored the file and sent three made-up rows, all to savings;
- the Validate button never appeared, and a batch that failed could not be corrected or retried;
- nothing could choose the savings product that receives checkoff;
- each line was recorded as money already in the bank, so nothing showed what the employer still owed.

**Decided (2026-12-23):**
1. Checkoff is built in two PRs: this phase makes it work, and phase 8 adds reversals.
2. Posting a batch records what the employer owes. Recording the employer's payment clears it, so the bank account shows one payment, as on the statement.
3. The file has separate savings, shares and loan columns, with a loan number for loan amounts. A line with only a total is split by the member's saved instruction, which must add up to that total exactly. Anything unclear is rejected.
4. A batch that stops partway can be retried.

**How it works:**
- **Employers** (`/checkoff/employers`): contact details, members with their payroll numbers, each member's instruction, what the employer owes, and its payments. A payroll number is unique among an employer's current members only, because employers use numbers again.
- **The file** is CSV, with columns found by their headings. The page reads it, shows it and lists its errors; the server checks the rows again. A second loan is one more line with the same payroll number, the loan amount and the loan number.
- **Validation** also finds what Banking and Loans would refuse: a missing product, a share amount that is not whole shares, and a loan that is unknown, belongs to someone else, is not being repaid, or owes less than the deduction. A failed batch can be validated again, replaced by a corrected file, or cancelled.
- **Posting** pays loans first, then shares, then savings. A refused line keeps its reason and the other lines go on. The batch stays Posting until each refused line is posted by **Retry** or ended by **Leave Out**. Every payment has a reference of its own, so a retry repeats nothing.
- **Independence:** whoever uploaded or validated a batch cannot post it, retry it or leave out its lines.

**Ledger:** account 1310, Checkoff Owed by Employers (subject `EMPLOYER_RECEIVABLE`). Existing workspaces get it from the workspace setup job.

| Event | Debit | Credit |
|---|---|---|
| A line is posted | 1310 | Savings, share capital, or loan principal and interest |
| The employer pays (`CHK-PAY-`) | Default payment channel | 1310 |

The balance check compares 1310 with what employers owe. A payment above that is accepted and shown as paid in advance. A payment cannot be dated in the future or in a locked financial year.

**Permissions:** no new ones. `checkoff.prepare` manages employers, members, instructions and batches; `checkoff.post` posts, retries, leaves out lines and records employer payments; `banking-products.manage` chooses the products that receive checkoff.

**Tests:** reading files, the split by instruction, each rejection, a batch with all three parts against the ledger, a refused line retried and left out, employer payments, and the independence rules.

### Phase 8: Reversals in CheckOff

Status: built.

**Decided (2026-12-23):**
1. If a member has already spent the money, that line is refused, with no override. The other lines go ahead.
2. The lines already posted by a batch that is stuck partway can be reversed.
3. Accountants request (`checkoff.reverse`) and Finance Managers approve (`checkoff.reverse.approve`), both as optional permissions of the templates.

**Decided (2026-12-25):**
1. A reversal is allowed when the employer has already paid for the line. The amount shows as paid in advance and counts towards the next batch. Paying it back to the employer is not included.
2. A mistaken employer payment is reversed with the same two permissions. Its bank reference can then be used again.
3. Reversing what a stuck line posted also ends that line, so a retry cannot post it again.
4. Lines that cannot be reversed are shown with their reasons before the request is sent, and every line is checked again when it is carried out.
5. A line has one open request at a time.

**How it works:**
- **Request:** Reverse Lines on the batch page covers the whole batch or chosen lines, with a reason. Reverse on the employer's statement covers one payment. Requests are decided at `/checkoff/reversals`; an approver sees all of them, anyone else their own.
- **Independence:** whoever asked for a reversal cannot decide it, nor can anyone who uploaded, validated or posted the batch (`CheckoffBatch.Posters` keeps everyone who did), or recorded the payment.
- **Carrying it out:** after approval, each line is handled in the background and gets its own outcome. Every part is checked first, so normally nothing moves on a refused line. Savings go back first, then shares, then loans, under the rules of phases 5 and 6. CheckOff asks through `ReverseCheckoffDepositCommand` and `ReverseCheckoffRepaymentCommand`; staff still cannot reverse these payments from the Banking or Loans pages.
- **Outcomes:** a line is Reversed, Refused, or Partly reversed. Partly reversed happens only when a later part is refused after an earlier one was already reversed, because the areas may use separate databases. An approver can retry the rest.
- **Loans with guarantors:** when the repayment closed the loan, the line waits until Banking has held the guarantors' savings again. Loans then sends `CheckoffRepaymentReversalFinished`, and the line goes on or ends.
- **Correcting a line:** upload it again in a new batch.

**Ledger:** each part's own journal is offset (`-REV`), so 1310 falls by what was reversed and the bank is not touched. Reversing an employer payment offsets its `CHK-PAY-` journal, and the employer owes the amount again. The balance check leaves out what was reversed.

**Rolling back:** the CheckOff migration refuses to go back once something was reversed, because the earlier version would count it as still owed or paid.

**Tests:** every part of a line against the ledger, money already spent, a loan that waits for Banking and is refused and retried, a stuck line, a line posted further after the request, employer payments, the independence rules, approvals and deliveries at the same time, and the migrations.

## Related, with its own plan

- **Loan-approval limits** for the credit committee (amount bands per product and committee level) are a Loans policy feature. They reuse phase 4's policy pattern, but belong in their own document.

## Order and dependencies

- 1 → 2 → 3 → 4, in that order:
  - Phase 4's branch scope needs phase 1.
  - Phase 4 changes how phase 3 recognises staff journals.
- 5 and 6 follow phase 3. Phase 8 needs 5, 6 and 7.
- Each phase updates the status table at the top of this document.
