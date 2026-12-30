# Production readiness Phase 2: review of books and financial controls

**Status:** reviewed 28 December 2026 against `main` at `fb2d8d67`. It compares each requirement of [Phase 2](production-readiness-delivery-plan.md#phase-2--reconcile-the-books-and-prove-financial-controls) with the code and the local demo data. The order at the end is a proposal, not an agreed design.

## Requirements

| Requirement | Built | Missing |
|---|---|---|
| Posting paths and account mappings | Every member money movement posts a balanced journal, except loan interest. Failed postings are listed and retried. The balance check compares the ledger with the records. | Loan interest. A choice of payment channel, and clearing accounts for channels other than checkoff. |
| Opening-balance import | Upload, dry run, control comparison and independent approval, through the API. The commands that load savings, shares, deposits and loans. | Posting an approved batch, the opening journal, the stored reconciliation report, suspense items, the guard on postings dated before the cutoff, and all pages. |
| Corrections by linked reversal | Manual journals, Banking, Loans and CheckOff, with independent approval ([journal controls programme](journal-controls-programme.md)). | Nothing found. |
| Period controls | Finished years are locked and reopened, safely against postings made at the same time. Every change is kept. | Monthly close, the close checklist, saved report totals and a second person's approval. |
| Reports | Trial balance, income statement and balance sheet on screen. | Cash flow, bank reconciliation, period movements and comparatives, PDF and Excel, all credit reports and the regulator's returns. |

## Defects

Defect 1 is fixed, and defects 2 to 4 are planned, in the [loan programme](loan-lifecycle-programme.md).

1. **New loans are never charged interest.** `LoanApplication.OutstandingInterest` starts at 0. Only an opening import sets it, and only a repayment reversal raises it. The schedule calculates the interest, but nothing uses it: a repayment goes to principal in full, and the loan closes once the principal is paid. All five loans paid out in the demo data have a schedule with interest, and none has been charged any.
2. **Arrears are never found.** Repayments do not mark schedule instalments as paid. `ScanForArrears` only writes a log line, and nothing schedules it.
3. **Nothing moves a loan to Defaulted.** A reversal can only return a loan to it. Guarantor recovery requires that status, so staff cannot reach it. The tests set the status directly in the database.
4. **A collection case cannot be opened for an ordinary loan.** `OpenCollectionCase` accepts Active or Arrears, but a paid-out loan stays Disbursed. Collections also has no pages.
5. **An approved opening-balance batch does nothing.** No code moves it to Posting or Posted.
6. **One person can lock or reopen a year alone.** The operating profile requires a second person. The lock also ignores differences in the balance check.
7. **The income statement starts on 1 January**, whatever month the SACCO's year ends in.

## Differences in the demo data

| Account | Difference (KES) | Cause |
|---|---|---|
| 1000 Cash in Hand | 200,000 | The manual test journal `DEMO-LIMIT-01` |
| 1100 Normal Loans to Members | 100,000 | Two rehearsal loans of 60,000 and 40,000, placed in the database on 24 November without a disbursement |
| 3000 Share Capital | 500,000 | The seeded opening journal `OB-001` has no member shares behind it |

None comes from a posting fault.

## Proposed order

1. **Loan interest, instalments and arrears** (defects 1 to 4). Repayments, statements, provisioning and credit reports all depend on it.
2. **Finish the opening-balance import** (defect 5).
3. **Payment channels and bank reconciliation.** M-Pesa posting needs the clearing accounts.
4. **Monthly close** with the checklist, a second person's approval and saved totals (defects 6 and 7).
5. **Reports:** cash flow, comparatives, exports, then the credit reports. The regulator's returns need the SACCO's confirmed reporting profile.

Finance still has to agree the account mappings, the interest rules and the report layouts before production.
