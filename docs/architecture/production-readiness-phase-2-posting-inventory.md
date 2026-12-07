# Production readiness Phase 2 — Posting-path inventory

**Status:** first deliverable of [production-readiness Phase 2](production-readiness-delivery-plan.md#phase-2--reconcile-the-books-and-prove-financial-controls), 29 November 2026. It lists every operation that moves member money and records whether a balanced journal reaches the Accounting ledger. It is based on the code on `main` and the local acceptance runs of 24–29 November ([Phase 1 evidence](production-readiness-phase-1-verification.md)).

## How posting works today

A source context (Loans, Banking, Membership) commits its change and publishes an integration event through its outbox. An Accounting consumer derived from `AccountingEventHandlerBase<TEvent>` (`LS.Infrastructure/Messaging/Consumers/Accounting`) does three things:

1. Loads the `TransactionTypeGlMapping` for the event's transaction type code.
2. Resolves each side (debit, credit, fee) from `EXPLICIT_GL`, `CHANNEL_ACCOUNT` or `PRODUCT_ACCOUNT` through `ResolveAccountId`.
3. Posts one journal through `ILedgerService`.

A rejection is written to `AccountingIntegrationErrors` (shown on `/accounting/dlq`) and is not retried.

### Journal requests

New postings use a neutral contract instead of a consumer per business event, so Accounting stays free of SACCO rules. The source context builds the balanced lines and publishes `JournalPostingRequestedIntegrationEvent` in its own commit; `JournalPostingRequestedConsumer` posts them. Each line names a ledger subject: its mapped control account is used, or the standard account code the line carries when nothing is mapped. A missing or inactive account goes to the dead-letter queue. A line marked `UsesInterestAccount` takes the mapping's interest account instead. Entries are in `SavingsJournals` and `ShareJournals`.

Every active workspace without accounts gets the standard chart (`StandardChartOfAccounts`), its posting rules and bank 1010 as the default payment channel from `ChartOfAccountsSetup`, within five minutes (`WorkspaceSetupJob`). It starts with no balances. `LoanProductLedgerSetup` then links each loan product to its principal account (1110 emergency, 1120 school, 1130 asset, otherwise 1100, by product name) and to interest income 4000. Links chosen by Finance are kept. Loan postings that failed before can be retried from the dead-letter queue.

The entries follow common SACCO practice and have not been reviewed by an accountant. All savings and share money goes through the default payment channel until requests carry one (gap B).

### Yearly savings interest

Members earn interest on the average of each day's closing balance, including money held as a loan guarantee. Days end at midnight in Kenya, and the year is January to December.

1. `CalculateSavingsInterestJob` records each finished day's estimated cost per product at the product's expected rate. It catches up missed days.
2. After the year ends, staff prepare the interest at `/banking/savings-interest` with the approved rate and the withholding tax rate. Amounts come from the transactions, so preparing is refused if any account's transactions do not add up to its balance.
3. Someone other than the preparer approves it, recording the AGM reference.
4. Payment adds the interest to each member's savings account and takes the tax as a separate transaction. An interrupted payment can be run again.

Closed accounts earn nothing. Opening balances earn from the day they were loaded, not from the cutover date. Interest credited daily by the old job is deducted from that year's interest. The withholding tax rate must be confirmed by a tax adviser: sources disagree on 5% or 15% for member deposits. The unfinished Dividends feature also holds a deposit interest rate; it must not pay deposit interest as well.

## Inventory

| Operation (command / job) | Context | Event published | Accounting consumer | Mapping code | Ledger result |
| --- | --- | --- | --- | --- | --- |
| Loan disbursement (`DisburseLoan`) | Loans | `LoanDisbursedIntegrationEvent` | Yes | `LOAN_DISBURSEMENT` (Dr `PRODUCT_ACCOUNT` / Cr `CHANNEL_ACCOUNT`) | **Fails**: "The product ledger account is missing" (gap A); channel is also null unless the caller passes one (gap B) |
| Loan repayment (`ProcessRepayment`) | Loans | `LoanRepaymentIntegrationEvent` | Yes | `LOAN_REPAYMENT` (Dr `CHANNEL_ACCOUNT` / Cr `PRODUCT_ACCOUNT`) | **Fails**: "The payment channel ledger account is missing" (gap B); would then hit gap A |
| Guarantor recovery (`ApplyGuarantorReservationOutcome`) | Loans ← Banking | `GuarantorRecoveryCompletedIntegrationEvent` | Yes | `GUARANTOR_RECOVERY` (explicit Dr 2000 / Cr 1100) | **Posts**: proven 24 and 29 November |
| BOSA member transaction (`PostBosaTransaction`) | Membership | `MemberTransactionPostedIntegrationEvent` | Yes | the transaction type name (e.g. `MEMBER_DEPOSIT`) | Posts only when the mapping is explicit/channel and the caller passes a channel; `PRODUCT_ACCOUNT` sides fail (gap A) |
| Savings deposit (`DepositSavings`) | Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Banking) | **Posts**: Dr payment channel (1010) / Cr member savings (2010 withdrawable, 2000 non-withdrawable) |
| Savings withdrawal (`WithdrawSavings`) | Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Banking) | **Posts**: Dr member savings (amount + fee) / Cr payment channel (amount) / Cr fee income (4100, fee) |
| Savings interest (`CalculateSavingsInterestJob`) | Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Banking) | **Posts** a daily estimate: Dr the product's interest account (5200) / Cr interest payable to members (2410). See [yearly savings interest](#yearly-savings-interest) |
| Yearly interest approval and payment (`ApproveSavingsInterest`, `PaySavingsInterest`) | Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Banking) | **Posts**: approval moves the year's cost to the approved amount (5200 against 2410, dated 31 December); payment is Dr 2410 / Cr member savings (net) / Cr withholding tax (2300) |
| Share purchase (`PurchaseShares`) | Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Banking; the `SHARE_PURCHASE` mapping is unused) | **Posts**: Dr payment channel (1010) / Cr share capital (3000) |
| Share transfer (`TransferShares`) | Banking | `ShareTransferredIntegrationEvent` | Not needed | — | No GL effect: shares move between members and total share capital is unchanged |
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
- **C — Banking events have no Accounting consumer (resolved).** Savings deposits, withdrawals and interest, and share purchases, now post through [journal requests](#journal-requests).
- **D — Banking commands publish no event.** Fixed/recurring deposits and FOSA teller transactions change balances without an outbox event. Fix: publish events from the same commit and add consumers.
- **E — No clearing or reconciliation view.** Checkoff remittances and channels have no clearing account or ledger-to-subledger tie-out. This is a later Phase 2 item (opening balances and control reconciliation), listed here so it is not lost.

**Replay (resolved).** Dead-letter records keep the source event identity (`SourceEventId`, backfilled from saved payloads).
- **Retry.** A retry moves a record to `Retrying` in the same commit that places the message in the new Accounting outbox. The consumer's outcome then resolves the record, or returns it to `Failed` with the new reason. A repeat failure updates its record instead of adding a duplicate.
- **Reissue.** Loan events saved before they carried a product are reissued by Loans from its own records, with the original identity and date. Ledger posting is idempotent by reference, so a replay never posts twice.
- **Local result.** All five failed loan postings (four disbursements and one repayment) were replayed on 29 November and resolved.
- **Remaining gap.** The ledger still differs from loan principal by the two 24 November rehearsal loans. They were placed in the database without an in-app disbursement, which is opening-balance work.

## Proposed order

1. ~~Gap A and B for loans~~: done in #44; DLQ replay done (retry and reissue).
2. ~~Gap C~~: done (savings, interest and share purchases). Transactions made before this change are not posted and need a backfill.
3. Gap D for fixed deposits and FOSA.
4. A ledger-to-subledger control check: loans outstanding vs 1100-series, deposits vs 2000-series, shares vs 3000. This becomes the regression gate for every later posting change.

The account mappings in each step need Finance agreement before production (see the delivery plan). The Jamii reference chart of accounts (codes 1000–5300) is the development baseline.
