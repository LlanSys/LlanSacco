# Loan interest, arrears and collections programme

Status: agreed 2026-12-29. Pull request 1 built 2026-12-29.

| Pull request | Scope | Status |
|---|---|---|
| 1 | Interest, instalments, repayments, reversals and the loan page | Built |
| 2 | Arrears, default, income on defaulted loans, and guarantor notice | Not started |
| 3 | Collections pages, cases and promises | Not started |

Update this table, and the pull request's own section, in each pull request.

It fixes defects 1 to 4 of the [Phase 2 review](production-readiness-phase-2-review.md#defects) and follows the credit policy in the [reference operating profile](reference-sacco-operating-profile.md#4-illustrative-credit-policy).

## Decisions (product owner, 2026-12-29)

1. **Early payoff** charges the current month's interest in full.
2. **Interest is income on the instalment's due date.** Interest for part of a month at year end waits for the monthly close work.
3. **Defaulted loans:** the member still owes the interest, but it stops counting as income until it is paid, and unpaid interest already counted is taken back out. This needs one new account. The SACCO's accountant confirms it.
4. **Overdue loans:** interest continues on unpaid principal, even after the term ends, but never on unpaid interest. Flat-rate loans stop at their scheduled total. There are no penalties.
5. **Timing:** a collection case opens after 7 days late, and a loan defaults at 90 days. It returns to normal once its arrears are cleared. Each SACCO can change both numbers.
6. **Guarantor recovery:** default alone never takes a guarantor's money. Staff record that written notice was given at least 30 days earlier, and a second person approves.
7. **Existing loans:** the instalments already due are charged, dated when they fell due. Past repayments keep their split.

Provisioning, rescheduling and write-offs are not included. Provisioning belongs with the credit reports. Rescheduling and write-offs need approvals of their own.

## Pull request 1: interest and instalments

**Charging.** `LoanAccount` (Domain) holds the rules, with no database behind it:
- Interest is charged on the principal owed at the end of the previous due date, so a payment during the month lowers the next month's interest, not this one's.
- The instalment stays as first planned. Interest takes its part, and the rest is principal. The last instalment takes whatever principal is left.
- Paying extra makes the plan shorter. If principal is still owed after the last planned instalment, a month is added at a time.
- Principal paid during a month whose instalment is not charged yet counts towards that instalment. This covers guarantor recoveries, and repayments from before interest was charged.

`ChargeLoanInterestCommand` charges what is due in one workspace, one transaction for each loan. `TenantLoanInterestJob` runs it at 00:30 Kenya time and catches up on missed days. Repayments and recoveries charge what is due first, so they never depend on the job.

**Repayments** pay, in order: interest brought forward from an opening import, charged instalments from the oldest (interest before principal), this month's instalment, then principal. A repayment that reaches this month's instalment charges its interest that day. One that only clears what is overdue does not, even when it settles the loan. `LoanRepaymentAllocation` keeps what each repayment paid on each instalment.

**Reversals.** Reversing a repayment restores the instalments it paid. Interest already charged is not recalculated. Reversing a disbursement also reverses the interest charged on it.

**Ledger**

| Event | Debit | Credit | Reference |
|---|---|---|---|
| Interest falls due | 1200 Interest Receivable | The product's interest account (4000) | `<disbursement>-INT-<instalment>` |
| Interest is paid | The payment channel, or 1310 for checkoff | 1200 Interest Receivable | The repayment's |

- `LOAN_INTEREST_RECEIVABLE` is a posting subject, so Finance can map it to another account.
- The balance check compares account 1200 with the interest members owe.
- A year cannot be locked while interest due in it is not charged. Interest due in a year that is already locked, for example after a reversal, is dated the day it is charged.

**Screens.** `/loans/applications/{id}` shows the balance, the instalments and the payments. The repayment dialog shows what is due and what settles the loan.
