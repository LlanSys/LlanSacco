# Production readiness Phase 2 — Posting-path inventory

**Status:** first deliverable of [production-readiness Phase 2](production-readiness-delivery-plan.md#phase-2--reconcile-the-books-and-prove-financial-controls), 29 November 2026. It lists every operation that moves member money and records whether a balanced journal reaches the Accounting ledger. It is based on the code on `main` and the local acceptance runs of 24–29 November ([Phase 1 evidence](production-readiness-phase-1-verification.md)).

## How posting works today

The context that moved the money (Loans or Banking) commits its change and publishes a [journal request](#journal-requests) through its outbox. Accounting posts it and knows nothing about loans or savings.

A rejection is written to `AccountingIntegrationErrors` (shown on `/accounting/dlq`) until someone retries it.

### Journal requests

Every automatic posting uses one neutral contract. The source context builds the balanced lines and publishes `JournalPostingRequestedIntegrationEvent` in its own commit; `JournalPostingRequestedConsumer` posts them. Each line names a ledger subject, supplied by the feature through `ILedgerSubjects`: its mapped control account is used, or the standard account code the line carries when nothing is mapped. Loan lines carry none, so an unlinked loan product is never posted to a guessed account. A missing or inactive account goes to the dead-letter queue. A line marked `UsesInterestAccount` takes the mapping's interest account instead. Entries are in `LoanJournals`, `SavingsJournals`, `ShareJournals`, `DepositJournals` and `FosaJournals`.

Every active workspace without accounts gets the standard chart (`StandardChartOfAccounts`), the accounts each feature supplies through `IStartingAccounts` (`BankingStartingAccounts`, `LoanStartingAccounts`) and bank 1010 as the default payment channel from `ChartOfAccountsSetup`, within five minutes (`WorkspaceSetupJob`). It starts with no balances. `LoanProductLedgerSetup` then links each loan product to its principal account (1110 emergency, 1120 school, 1130 asset, otherwise 1100, by product name) and to interest income 4000. Links chosen by Finance are kept. Loan postings that failed before can be retried from the dead-letter queue.

The entries follow common SACCO practice and have not been reviewed by an accountant. All savings and share money goes through the default payment channel until requests carry one (gap B).

### Yearly savings interest

Members earn interest on the average of each day's closing balance, including money held as a loan guarantee. Days end at midnight in Kenya, and the year ends in the month set at `/banking/settings` (December by default). That month cannot change once yearly interest has been prepared.

1. `CalculateSavingsInterestJob` records each finished day's estimated cost per product at the product's expected rate. It catches up missed days.
2. After the year ends, staff prepare the interest at `/banking/savings-interest` with the approved rate. Tax uses the saved rate. Amounts come from the transactions, so preparing is refused if any account's transactions do not add up to its balance.
3. Someone other than the preparer approves it, recording the AGM reference.
4. Payment adds the interest to each member's savings account and takes the tax as a separate transaction. An interrupted payment can be run again.

A closed account earns for the days it held money; staff pay that interest out from the member's Savings tab. An opening balance earns from the day after cutover, whenever it was loaded (`SavingsTransaction.EffectiveAt`). When cutover falls mid-year, interest for the earlier months is not known to the app. Interest credited daily by the old job is deducted from that year's interest.

### Withholding tax on interest

The saved rate (`BankingSettings.InterestTaxRate`) starts at 15% and applies to savings and fixed deposit interest. The [Income Tax Act 2026](https://www.kra.go.ke/images/publications/Income-Tax-Act-2026.pdf), Third Schedule paragraph 5(h)(iii), sets 15% as a final tax on interest paid to resident individuals. Some SACCOs deduct 5% on both, so each SACCO should confirm its rate with a tax adviser. Members marked as not resident in Kenya for tax pay `NonResidentInterestTaxRate` instead, which also starts at 15% (paragraph 3(e)).

### Dividends

Members earn a yearly dividend on the average of each day's closing share value. It covers shares only; savings interest is paid separately.

1. After the year ends, staff prepare the dividend at `/banking/dividends` with the rate and the savings product to pay into. Preparing is refused if any share account's transactions do not add up to its value, or if the dividend is more than the surplus left to share out.
2. Finance locks the financial year, so its surplus can no longer change. Staff then use **Reserve transfer** on the same page to move the required part of the surplus to the statutory reserve.
3. Someone other than the preparer approves it, recording the AGM reference and confirming that the accounts are audited. Approval is refused until the reserve transfer is in the ledger and the SACCO would still meet every capital minimum after the dividend.
4. Payment adds the dividend to each member's savings account and takes the tax as a separate transaction. A member without an account in that product gets one. An interrupted payment can be run again.

| Event | Debit | Credit |
|---|---|---|
| Reserve transfer, dated the day it is recorded | 3100 Retained Earnings | 3200 Statutory Reserve Fund (or the account mapped to `STATUTORY_RESERVE`) |
| Approval, dated the day of approval | 3100 Retained Earnings | 2400 Dividends Payable |
| Payment | 2400 Dividends Payable | Member savings, and 2300 for the tax |

No closing entry moves a year's result into account 3100, so the surplus left to share out (`ILedgerSurplus`) is account 3100 together with all income and expenses to the end of that year. A reserve transfer posted as a manual journal is not recognised; reverse it and use the button.

**Reserves and capital.** Each SACCO sets these in Banking Settings. The capital minimums start at the deposit-taking ones; one button switches to the other set, and 0 turns a check off.

| Setting | Deposit-taking (2010, regulation 9) | Non-deposit-taking (2020, regulation 11) |
|---|---|---|
| Surplus moved to the statutory reserve | 20% | 20% |
| Core capital | KES 10 million | KES 5 million |
| Core capital to total assets | 10% | 8% |
| Core capital to members' deposits | 8% | 5% |
| Institutional capital to total assets | 8% | not required |
| Institutional capital to core capital | not required | 50% |

`DividendRules` works these out from the ledger as it is now. Core capital is all equity accounts, every earlier year's result, half of this year's surplus (or all of a loss), less the dividend and less the "Not counted as capital" setting, where Finance enters revaluation gains and investments in other institutions. Institutional capital is core capital without members' shares. The app does not check liquidity or produce the regulator's returns.

The tax rate (`BankingSettings.DividendTaxRate`) starts at 5%, from the Income Tax Act's Third Schedule paragraph 5(e). Non-residents pay `NonResidentDividendTaxRate`, which starts at 15% (paragraph 3(d)). Whether a member is resident is set at onboarding or on the member's page, and counts when the dividend or interest is prepared. The [SACCO regulations for non-deposit-taking business, 2020](https://new.kenyalaw.org/akn/ke/act/ln/2020/82/eng@2022-12-31) allow a dividend only from a surplus, after transfers to reserves, when capital requirements are met (regulation on shares, paragraphs 3 and 4), and never from borrowed money (regulation 51). The [2010 rules for deposit-taking SACCOs](https://new.kenyalaw.org/akn/ke/act/ln/2010/95/eng@2022-12-31) say the same (regulation 21(4) and (5)), with higher capital minimums (regulation 9).

An opening holding earns from the day after cutover. Dividends for earlier months of that year are not known to the app.

The old Dividends context was an unfinished outline and has been removed. Its empty tables may remain in existing databases; nothing reads them.

### Fixed deposits and teller cash

A fixed deposit takes one payment of at least the product's minimum, and its term starts on that day. A recurring deposit takes payments of at least the minimum until it matures. There are no fixed deposit screens yet.

Deposit interest is simple daily interest. It is calculated each night and catches up missed days. The opening day earns interest and the maturity day does not. `DepositAccount.InterestInLedger` records how much accrued interest has been posted, so interest accrued before posting existed is posted by the next run.

Tax is deducted when interest is paid at maturity.

Closing a till sets its balance to the cash counted. A shortage is held as recoverable (1300) and an overage as unallocated funds (2200) until Finance resolves it.

Tills and vaults are managed at `/banking/tellers`. Cash comes from the bank into a vault, then from the vault to an open till. A vault's opening cash is recorded once and posts nothing, because the opening balances already include it. A teller may have one open till, and only that teller can use it to serve members (the FOSA tab on a member's page).

### Who can pay in

Savings, shares, fixed deposits and counter cash are accepted only from approved members (`IMemberDirectory.CanPayInAsync`). Suspended and inactive members can still pay in; pending, rejected and closed ones cannot. Payroll deductions for savings or shares are stopped when the batch is checked. Withdrawals, loan repayments and opening balances are not affected.

### Past transactions

The panel on `/accounting/dlq` finds savings, share, fixed deposit and teller transactions with no journal, and posts them with their original dates. It leaves out opening balances and anything from the last hour. Staff choose the first day, which must be after the opening journal and anything entered by hand, or that money is counted twice. Posting again adds nothing.

### Balance check

`/accounting/balance-check` compares each ledger account with the records behind it as they are now: savings, shares, fixed deposits, FOSA accounts, what employers owe for checkoff, loan principal, loan interest members owe, interest owed to members, and cash in tills and vaults. The Accounting dashboard shows the result. Each context reports its totals through `ISubledgerBalances`, so a new kind of member balance must be added there. Accounting finds the account the same way it does for a journal line.

Cash is compared only once a till or vault exists. Loan penalties are left out because they reach the ledger only when paid. Nothing is corrected automatically.

### Locked financial years

A finished year is locked at `/accounting/financial-years` (permission `financial-years.close`). Nothing can then be posted in that year or before it, whether by hand or from another context; a refused automatic posting goes to the dead-letter queue. `LedgerService` enforces this, and a database lock keeps a posting and a change of lock from overlapping.

A year cannot be locked while postings have failed, its savings interest is waiting for approval, or loan interest due in it is not charged. Approving interest posts on the year's last day, so it is refused once the year is locked. The newest locked year can be reopened, with a reason. `LedgerLock` keeps every change. The year end comes from Banking settings through `IFinancialCalendar`, and cannot move once a year has been locked.

No closing entry moves the year's surplus to retained earnings: the balance sheet works it out from all income and expenses to date.

The trial balance, income statement and balance sheet take calendar dates (`DateOnly`) and cover whole days in Kenya, as the lock does.

## Inventory

| Operation (command / job) | Context | Event published | Accounting consumer | Mapping code | Ledger result |
| --- | --- | --- | --- | --- | --- |
| Loan disbursement (`DisburseLoan`) | Loans | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Loans) | **Posts**: Dr the loan product's account / Cr payment channel (1010) |
| Loan interest (`ChargeLoanInterest`, repayments and recoveries) | Loans | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Loans) | **Posts** on each instalment's due date: Dr loan interest receivable (1200) / Cr the loan product's interest account (4000). See the [loan programme](loan-lifecycle-programme.md). |
| Loan repayment (`ProcessRepayment`) | Loans | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Loans) | **Posts**: Dr payment channel (1010) / Cr the loan product's account (principal), loan interest receivable (1200), and penalty income (4200) |
| Guarantor recovery (`ApplyGuarantorReservationOutcome`) | Loans ← Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Loans) | **Posts**: Dr each guarantor's savings product account / Cr the loan product's account. No cash moves |
| Savings deposit (`DepositSavings`) | Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Banking) | **Posts**: Dr payment channel (1010) / Cr member savings (2010 withdrawable, 2000 non-withdrawable) |
| Savings withdrawal (`WithdrawSavings`) | Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Banking) | **Posts**: Dr member savings (amount + fee) / Cr payment channel (amount) / Cr fee income (4100, fee) |
| Savings interest (`CalculateSavingsInterestJob`) | Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Banking) | **Posts** a daily estimate: Dr the product's interest account (5200) / Cr interest payable to members (2410). See [yearly savings interest](#yearly-savings-interest) |
| Yearly interest approval and payment (`ApproveSavingsInterest`, `PaySavingsInterest`) | Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Banking) | **Posts**: approval moves the year's cost to the approved amount (5200 against 2410, dated the last day of the financial year); payment is Dr 2410 / Cr member savings (net) / Cr withholding tax (2300) |
| Share purchase (`PurchaseShares`) | Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Banking) | **Posts**: Dr payment channel (1010) / Cr share capital (3000) |
| Share transfer (`TransferShares`) | Banking | `ShareTransferredIntegrationEvent` | Not needed | — | No GL effect: shares move between members and total share capital is unchanged |
| Fixed/recurring deposit in and out (`DepositToAccount`, `WithdrawFromDeposit`) | Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Banking) | **Posts**: payment channel (1010) against fixed deposits (2020); a flat early-withdrawal penalty goes to 4200, and forfeited interest reverses its cost |
| Deposit interest and maturity (`CalculateDepositInterestJob`, `ProcessDepositMaturitiesJob`) | Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Banking) | **Posts** daily: Dr the product's interest account (5200) / Cr interest payable (2410). At maturity: Dr 2410 / Cr 2020 (net) / Cr withholding tax (2300). See [fixed deposits](#fixed-deposits-and-teller-cash) |
| FOSA over-the-counter (`OverTheCounterTransaction`) | Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Banking) | **Posts**: cash in hand (1000) against member savings (2010) |
| Till closing (`CloseTill`) | Banking | `JournalPostingRequestedIntegrationEvent`, only when the count differs | Yes | — (entries built by Banking) | **Posts**: shortage Dr 1300 / Cr 1000; overage Dr 1000 / Cr 2200 |
| Cash between bank and vault (`MoveCash`) | Banking | `JournalPostingRequestedIntegrationEvent` | Yes | — (entries built by Banking) | **Posts**: cash in hand (1000) against the payment channel (1010) |
| Till to vault, vault to till (`VaultTransfer`, `MoveCash`) | Banking | Not needed | Not needed | — | No GL effect: tills and vaults share account 1000 |
| Guarantor reserve/release/commit | Banking | reservation outcome (internal) | — | — | No GL effect expected: holds are not ledger movements |
| Checkoff batch posting (`MasterCheckoffBatchJob` → `ChildCheckoffChunkJob`) | CheckOff | via `DepositSavings`, `PurchaseShares`, `ProcessRepayment` | inherited | inherited | Debits 1310 Checkoff Owed by Employers instead of the payment channel |
| Employer payment (`RecordEmployerPayment`) | CheckOff | `JournalPostingRequestedIntegrationEvent` | Yes | Reference unique per employer | Debits the default payment channel and credits 1310 |
| Checkoff line reversal (`ReverseCheckoffLine`) | CheckOff | via `ReverseCheckoffDeposit`, `ReverseCheckoffRepayment` | Yes | One open request per line; each part is reversed at most once | Offsets the journals of the line's own parts, so 1310 falls |
| Employer payment reversal (`ApproveCheckoffReversal`) | CheckOff | `JournalPostingRequestedIntegrationEvent.Reversal` | Yes | One reversal per payment | Offsets the `CHK-PAY-` journal |
| Dividend approval and payment (`ApproveDividend`, `PayDividend`) | Banking | `JournalPostingRequestedIntegrationEvent` | yes | yes | Done; see [Dividends](#dividends) |
| Payroll run (`RunPayroll`) | HR | **None** | — | — | No GL effect; decide whether staff payroll is in the first SACCO's ledger scope |
| Manual journal (`CreateJournal`) | Accounting | — | direct | — | Posts once an independent approver accepts it; corrected by a linked reversal. See the [journal controls programme](journal-controls-programme.md) |

## Gaps

- **A — Product ledger account never resolves (resolved).** Products are linked to ledger accounts in `LedgerAccountMapping`, and journal lines name the product.
- **B — Payment channel is optional and unvalidated.** `PaymentChannelGlAccountId` defaults to `null` on disbursement and repayment requests, so they use the default payment channel. Fix: require a known channel (cash, bank, M-Pesa, checkoff clearing) at the API, validate it against active Asset accounts, and default it from tenant configuration where the SACCO approves one.
- **C — Banking events have no Accounting consumer (resolved).** Savings deposits, withdrawals and interest, and share purchases, now post through [journal requests](#journal-requests).
- **D — Banking commands publish no event (resolved).** Fixed/recurring deposits and FOSA teller transactions now post through [journal requests](#journal-requests).
- **E — No clearing view for payment channels.** Checkoff is resolved: what employers owe is on account 1310 and in the balance check. Other channels have no clearing account. Member balances are covered by the [balance check](#balance-check).

**Replay (resolved).** Dead-letter records keep the source event identity (`SourceEventId`, backfilled from saved payloads).
- **Retry.** A retry moves a record to `Retrying` in the same commit that places the message in the new Accounting outbox. The consumer's outcome then resolves the record, or returns it to `Failed` with the new reason. A repeat failure updates its record instead of adding a duplicate.
- **Reissue.** Loan events saved before Loans published journal requests are rebuilt by Loans from its own records, with the original identity and date (`ILedgerEventReissuer`). Ledger posting is idempotent by reference, so a replay never posts twice.
- **Local result.** All five failed loan postings (four disbursements and one repayment) were replayed on 29 November and resolved.
- **Remaining gap.** The ledger still differs from loan principal by the two 24 November rehearsal loans. They were placed in the database without an in-app disbursement, which is opening-balance work.

## Proposed order

1. ~~Gap A and B for loans~~: done in #44; DLQ replay done (retry and reissue).
2. ~~Gap C~~: done (savings, interest and share purchases). Earlier transactions: see [past transactions](#past-transactions).
3. ~~Gap D for fixed deposits and FOSA~~: done. Earlier transactions: see [past transactions](#past-transactions).
4. ~~A ledger-to-subledger control check~~: done, see [balance check](#balance-check). The posting tests assert it.

The account mappings in each step need Finance agreement before production (see the delivery plan). The Jamii reference chart of accounts (codes 1000–5300) is the development baseline.
