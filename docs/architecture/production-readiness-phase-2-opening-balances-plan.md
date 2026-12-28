# Production readiness Phase 2 — Opening-balance import plan

**Status:** plan accepted, 29 November 2026. Steps 1 to 3 are built, and step 4 up to approval. Posting an approved batch (step 4) the pages (step 5) and the cutoff guard (step 6) are not (28 December 2026). D1–D6 were accepted as recommended on 29 November 2026 as the development baseline. D3 (legacy members) and D5 (suspense) are business policy, and the first SACCO's Compliance and Finance owners must confirm them before production use. This covers the second item of [production-readiness Phase 2](production-readiness-delivery-plan.md#phase-2--reconcile-the-books-and-prove-financial-controls): a repeatable opening-balance import and dry run. The import needs a cutoff, source row identifiers, versioned mappings, exception output and authorized execution. It must reconcile member balances to control accounts and the imported trial balance to the source books. It must leave no unexplained control difference, and survive reruns and interruptions without duplicate journals. Decisions D1–D6 are recorded at the end.

## Starting point

- **No import code exists.** There is no CSV or Excel parsing and no opening-balance permission. The only bulk mechanism is CheckOff: a batch with staged rows, validation, then posting in chunks. Each row is posted through the normal commands (`DepositSavings`, `PurchaseShares`, `ProcessRepayment`) with a deterministic idempotency reference (`CHK:{row}:S`). That pattern is reused here.
- **Subledgers change only through business commands, and those commands publish ledger events.** Loading opening balances through them would post the opening book twice: once per member event and once as the opening journal.
- **Loans can only reach `Disbursed` through `DisburseLoan`.** That path needs approval and two guarantors, and it publishes a disbursement event. `LoanApplication.Status` has a public setter, so nothing stops a direct write; the 24 November rehearsal loans were made that way. That is why the ledger is short by exactly their principal.
- **Accounting gaps:**
  - journals have no source or kind field;
  - there is no accounting period or lock date;
  - `LedgerService` is idempotent per `(TenantId, ReferenceNumber)`, which an import can rely on.
- **Index gaps to fix first:**
  - `SavingsAccount` is unique on `(MemberId, SavingsProductId)` without `TenantId`;
  - `DepositTransaction.Reference` has no unique index.
- **Test fixture:** `reference-sacco-acceptance-fixtures.json` → `financeBook` already defines a synthetic opening book (KES 820,000 debits = credits) and a three-member schedule that reconciles to it. Acceptance cases F01–F03 use it.

## Design

### Principle: one opening journal, subledgers loaded without ledger events

- **Accounting** posts the **approved opening trial balance as one opening journal**: reference `OB:{batchId}`, kind `Opening`, dated at the cutoff.
- **Subledgers** (member, savings, deposit, share and loan records) are loaded with **opening entries that publish no ledger event**:
  - savings and deposit transactions of type `Opening`;
  - share transactions of type `Opening`;
  - loans created directly as `Active` by an import-only command, with their outstanding principal and a schedule for the remaining term.
- **Reconciliation** then proves the two sides agree. For each control account mapped in `LedgerAccountMappings`:

  `sum(member opening balances of products mapped to that account) = opening journal balance of that account`

  Any difference blocks the batch, or becomes an approved suspense item (D5).

### Batch lifecycle (modelled on CheckOff)

| State | What happens | Who |
| --- | --- | --- |
| `Staged` | Templates uploaded: members, savings, deposits, shares, loans, GL trial balance. Every row keeps its source row identifier and the mapping version used | Preparer (`opening-balances.prepare`) |
| `Validated` (dry run) | Each row is checked: member match or create, product → ledger mapping, amounts, cutoff date, duplicate source IDs. The control comparison is computed. Exceptions are listed per row and the batch can be exported. **Nothing is written to subledgers or the GL** | System |
| `Approved` | A second person approves the exact dry-run result. Approval records who, when, the batch hash and the control totals. Changing any row returns the batch to `Staged` | Approver (`opening-balances.approve`), never the preparer |
| `Posting` | Rows are posted in chunks, each row in its own transaction with deterministic references `OB:{batch}:{row}:{component}`. Row status moves `Validated → Processed`. Any interrupted run can restart and continues from unprocessed rows | System |
| `Posted` | The opening journal is posted after all rows, then the reconciliation report is produced and stored with the batch | System |

**Rerun and interruption safety:**
- Every write uses a deterministic reference backed by a unique index.
- Re-posting a processed row is a no-op.
- The opening journal reuses `LedgerService` idempotency.
- Two batches with the same cutoff for the same tenant are refused unless the first was rejected before posting.

### Code changes, in order

1. **Fix the index gaps.** Make the `SavingsAccount` index unique per tenant and add a unique index on `DepositTransaction.Reference`.
2. **Journal kind.** Add `Journal.Kind` (`Operational`, `Opening`, later `Correction` and `Close`) and an optional `SourceBatchId`. A reporting date for the opening book follows from this.
3. **Opening entries, one per context.**
   - Banking: `RecordOpeningSavingsBalance`, `RecordOpeningDepositBalance`, `RecordOpeningShareHolding`.
   - Loans: `ImportOpeningLoan`, covering principal, interest rate, remaining term, next due date and schedule.

   Each is internal to its context, idempotent by reference, and publishes no ledger event.
4. **Opening-balance batch:** where it lives is decision D1. It covers:
   - the staging entities;
   - upload and template parsing (D2);
   - the validator and dry-run report;
   - approval;
   - the posting job, which dispatches the commands from step 3;
   - posting the opening journal and storing the reconciliation report.

   The permissions `opening-balances.prepare` and `opening-balances.approve` get a migration.
5. **UI:** a batch page with upload, row exceptions, control comparison, approval, progress and the reconciliation report.
6. **Cutoff guard:** while an opening batch is unposted, operational postings dated on or before the cutoff are refused. The full period close is a later Phase 2 item.

### Acceptance

- **F01:** import the `financeBook` opening book. KES 820,000 opening debits = credits, and member savings, deposits, shares and loan principal reconcile to their control accounts.
- **F02:** repeat the import; no second effect.
- **F03:** interrupt posting mid-batch, restart, then compare row counts, control totals and journal count (exactly one opening journal).
- **Exceptions:** an unknown member, an unmapped product, a negative amount and a duplicate source ID each produce an exception in the dry run and block approval.
- **Difference:** a trial balance that disagrees with member totals blocks posting, or creates an approved suspense item (D5).
- **Local data:** the two 24 November rehearsal loans are brought into the ledger through this path. That is the clean way to close today's 100,000 difference between ledger account 1100 and loan principal.

## Decisions (accepted 29 November 2026)

| # | Decision | Options | Recommendation |
| --- | --- | --- | --- |
| D1 | Where the batch lives | (a) a new **Cutover** bounded context with its own DbContext and migrations, dispatching commands to the other contexts like CheckOff does; (b) inside Accounting | **(a)**: an import touches four contexts, and Accounting must not write Banking or Loans data |
| D2 | Input format | (a) CSV templates uploaded in the UI, parsed server-side; (b) JSON rows through the API only (CheckOff style); (c) Excel | **(a)** with a published template and a size limit; JSON stays available to scripts |
| D3 | Members that only exist in the legacy system | (a) import as `Active` with KYC status `LegacyAttested`, plus a re-verification flag; (b) require normal onboarding and approval first, so the import only matches existing members | Compliance decides; **(a)** with re-verification is usual for a cutover |
| D4 | Loan schedules | (a) regenerate from outstanding principal, rate and remaining term; (b) import the legacy schedule rows | **(a)** for the first SACCO, unless Finance needs the legacy arrears history; arrears at cutoff are carried as an opening arrears amount |
| D5 | Control differences | (a) block until the source is corrected; (b) allow approved suspense items with owner, reason and clearance date | **(b)**, as the delivery plan describes, approved by a second person and visible until cleared |
| D6 | Legacy guarantor holds | Import open pledges and holds with the loans, or adopt them afterwards through the existing legacy reconciliation (G15) | **G15 adoption** after import; it already explains and blocks unexplained holds |

Finance must also approve the opening chart and mapping version for the first SACCO. The Jamii reference chart is the development baseline.
