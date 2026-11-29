# Production readiness Phase 2 — Posting-path inventory

**Status:** first deliverable of [production-readiness Phase 2](production-readiness-delivery-plan.md#phase-2--reconcile-the-books-and-prove-financial-controls), 29 November 2026. It lists every operation that moves member money and records whether a balanced journal reaches the Accounting ledger. It is based on the code on `main` and the local acceptance runs of 24–29 November ([Phase 1 evidence](production-readiness-phase-1-verification.md)).

## How posting works today

A source context (Loans, Banking, Membership) commits its change and publishes an integration event through its outbox. An Accounting consumer derived from `AccountingEventHandlerBase<TEvent>` (`LS.Infrastructure/Messaging/Consumers/Accounting`) does three things:

1. Loads the `TransactionTypeGlMapping` for the event's transaction type code.
2. Resolves each side (debit, credit, fee) from `EXPLICIT_GL`, `CHANNEL_ACCOUNT` or `PRODUCT_ACCOUNT` through `ResolveAccountId`.
3. Posts one journal through `ILedgerService`.

A rejection is written to `AccountingIntegrationErrors` (shown on `/accounting/dlq`) and is not retried.

## Inventory

| Operation (command / job) | Context | Event published | Accounting consumer | Mapping code | Ledger result |
| --- | --- | --- | --- | --- | --- |
| Loan disbursement (`DisburseLoan`) | Loans | `LoanDisbursedIntegrationEvent` | Yes | `LOAN_DISBURSEMENT` (Dr `PRODUCT_ACCOUNT` / Cr `CHANNEL_ACCOUNT`) | **Fails**: "The product ledger account is missing" (gap A); channel is also null unless the caller passes one (gap B) |
| Loan repayment (`ProcessRepayment`) | Loans | `LoanRepaymentIntegrationEvent` | Yes | `LOAN_REPAYMENT` (Dr `CHANNEL_ACCOUNT` / Cr `PRODUCT_ACCOUNT`) | **Fails**: "The payment channel ledger account is missing" (gap B); would then hit gap A |
| Guarantor recovery (`ApplyGuarantorReservationOutcome`) | Loans ← Banking | `GuarantorRecoveryCompletedIntegrationEvent` | Yes | `GUARANTOR_RECOVERY` (explicit Dr 2000 / Cr 1100) | **Posts**: proven 24 and 29 November |
| BOSA member transaction (`PostBosaTransaction`) | Membership | `MemberTransactionPostedIntegrationEvent` | Yes | the transaction type name (e.g. `MEMBER_DEPOSIT`) | Posts only when the mapping is explicit/channel and the caller passes a channel; `PRODUCT_ACCOUNT` sides fail (gap A) |
| Savings deposit (`DepositSavings`) | Banking | `SavingsDepositedIntegrationEvent` | **None** | — | **Nothing posted, no error** (gap C) |
| Savings withdrawal (`WithdrawSavings`) | Banking | `SavingsWithdrawnIntegrationEvent` | **None** | — | Nothing posted (gap C) |
| Savings interest (`CalculateSavingsInterestJob`) | Banking | `SavingsInterestAppliedIntegrationEvent` | **None** | — | Nothing posted (gap C) |
| Share purchase (`PurchaseShares`) | Banking | `SharePurchasedIntegrationEvent` | **None** | `SHARE_PURCHASE` mapping exists but is unused | Nothing posted (gap C) |
| Share transfer (`TransferShares`) | Banking | `ShareTransferredIntegrationEvent` | **None** | — | Nothing posted (gap C); an internal transfer may need no GL effect, to be decided |
| Fixed/recurring deposit in and out, maturity (`DepositToAccount`, `WithdrawFromDeposit`, `ProcessDepositMaturitiesJob`) | Banking | **None** | — | — | Nothing posted (gap D) |
| FOSA over-the-counter (`OverTheCounterTransaction`) | Banking | **None** | — | — | Nothing posted (gap D) |
| Guarantor reserve/release/commit | Banking | reservation outcome (internal) | — | — | No GL effect expected: holds are not ledger movements |
| Checkoff batch posting (`MasterCheckoffBatchJob` → `ChildCheckoffChunkJob`) | CheckOff | via `DepositSavings`, `PurchaseShares`, `ProcessRepayment` | inherited | inherited | Inherits gaps A–C; employer remittance clearing is not modelled (gap E) |
| Dividend payout (`PostDividendDistributions`) | Dividends | **None** (`TODO` enqueue) | — | — | Not implemented; owned by production-readiness Phase 4 |
| Payroll run (`RunPayroll`) | HR | **None** | — | — | No GL effect; decide whether staff payroll is in the first SACCO's ledger scope |
| Manual journal (`CreateJournal`) | Accounting | — | direct | — | Posts directly; correction and approval controls are a later Phase 2 item |

## Gaps

- **A — Product ledger account never resolves.** Every handler passes `null` as the product account to `ResolveAccountId`, and loan, savings and share products have no GL account field. Any mapping side set to `PRODUCT_ACCOUNT` therefore always fails. Fix: give products their control-account mapping, either a GL account on the product or a product-to-GL mapping table owned by Accounting. Carry the product identity on the event and resolve it in the consumer.
- **B — Payment channel is optional and unvalidated.** `PaymentChannelGlAccountId` defaults to `null` on disbursement, repayment and BOSA requests, so `CHANNEL_ACCOUNT` sides fail. Fix: require a known channel (cash, bank, M-Pesa, checkoff clearing) at the API, validate it against active Asset accounts, and default it from tenant configuration where the SACCO approves one.
- **C — Banking events have no Accounting consumer.** Five published Banking events are not consumed. Fix: add consumers with explicit transaction type codes and mappings for deposits, withdrawals, interest and share purchase, and decide the GL treatment of share transfers.
- **D — Banking commands publish no event.** Fixed/recurring deposits and FOSA teller transactions change balances without an outbox event. Fix: publish events from the same commit and add consumers.
- **E — No clearing or reconciliation view.** Checkoff remittances and channels have no clearing account or ledger-to-subledger tie-out. This is a later Phase 2 item (opening balances and control reconciliation), listed here so it is not lost.

A failed posting is written once to the DLQ and never retried, so existing books already diverge. Locally, four disbursements and one repayment sit in `AccountingIntegrationErrors`. After the fix they need a controlled replay that posts once and keeps the original event identity.

## Proposed order

1. Gap A and B for loans: disbursement and repayment post balanced journals with product control and channel accounts; replay the DLQ items once.
2. Gap C for savings deposits and withdrawals, then interest and share purchase.
3. Gap D for fixed deposits and FOSA.
4. A ledger-to-subledger control check: loans outstanding vs 1100-series, deposits vs 2000-series, shares vs 3000. This becomes the regression gate for every later posting change.

The account mappings in each step need Finance agreement before production (see the delivery plan). The Jamii reference chart of accounts (codes 1000–5300) is the development baseline.
