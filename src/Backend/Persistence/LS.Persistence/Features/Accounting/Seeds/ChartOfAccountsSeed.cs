using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using System;
using System.Collections.Generic;

namespace LS.Persistence.Features.Accounting.Seeds;

internal static class ChartOfAccountsSeed
{
    private static readonly DateTimeOffset SeedCreatedAt = new(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    private static readonly Guid SeedTenantId = new("0194f700-0000-7000-8000-000000000001");
    private const string SystemUser = "System";

    public static readonly Guid CashInHandId = Guid.Parse("0194f700-1000-7000-8000-000000001000");
    public static readonly Guid BankOperatingId = Guid.Parse("0194f700-1000-7000-8000-000000001010");
    public static readonly Guid MpesaId = Guid.Parse("0194f700-1000-7000-8000-000000001020");
    public static readonly Guid NormalLoansId = Guid.Parse("0194f700-1000-7000-8000-000000001100");
    public static readonly Guid EmergencyLoansId = Guid.Parse("0194f700-1000-7000-8000-000000001110");
    public static readonly Guid SchoolFeeLoansId = Guid.Parse("0194f700-1000-7000-8000-000000001120");
    public static readonly Guid AssetFinanceLoansId = Guid.Parse("0194f700-1000-7000-8000-000000001130");
    public static readonly Guid InterestReceivableId = Guid.Parse("0194f700-1000-7000-8000-000000001200");
    public static readonly Guid AccountsReceivableId = Guid.Parse("0194f700-1000-7000-8000-000000001300");
    public static readonly Guid PPEId = Guid.Parse("0194f700-1000-7000-8000-000000001400");
    public static readonly Guid IntangibleAssetsId = Guid.Parse("0194f700-1000-7000-8000-000000001410");

    public static readonly Guid MemberDepositsId = Guid.Parse("0194f700-2000-7000-8000-000000002000");
    public static readonly Guid MemberSavingsId = Guid.Parse("0194f700-2000-7000-8000-000000002010");
    public static readonly Guid FixedDepositsId = Guid.Parse("0194f700-2000-7000-8000-000000002020");
    public static readonly Guid AccountsPayableId = Guid.Parse("0194f700-2000-7000-8000-000000002100");
    public static readonly Guid UnallocatedFundsId = Guid.Parse("0194f700-2000-7000-8000-000000002200");
    public static readonly Guid StatutoryDeductionsPayableId = Guid.Parse("0194f700-2000-7000-8000-000000002300");
    public static readonly Guid DividendsPayableId = Guid.Parse("0194f700-2000-7000-8000-000000002400");
    public static readonly Guid ExternalBorrowingsId = Guid.Parse("0194f700-2000-7000-8000-000000002500");

    public static readonly Guid ShareCapitalId = Guid.Parse("0194f700-3000-7000-8000-000000003000");
    public static readonly Guid RetainedEarningsId = Guid.Parse("0194f700-3000-7000-8000-000000003100");
    public static readonly Guid StatutoryReserveId = Guid.Parse("0194f700-3000-7000-8000-000000003200");

    public static readonly Guid InterestIncomeLoansId = Guid.Parse("0194f700-4000-7000-8000-000000004000");
    public static readonly Guid InterestIncomeInvestmentsId = Guid.Parse("0194f700-4000-7000-8000-000000004010");
    public static readonly Guid FeeIncomeId = Guid.Parse("0194f700-4000-7000-8000-000000004100");
    public static readonly Guid LoanAppFeesId = Guid.Parse("0194f700-4000-7000-8000-000000004110");
    public static readonly Guid PenaltyIncomeId = Guid.Parse("0194f700-4000-7000-8000-000000004200");
    public static readonly Guid OtherOperatingIncomeId = Guid.Parse("0194f700-4000-7000-8000-000000004300");

    public static readonly Guid PersonnelExpensesId = Guid.Parse("0194f700-5000-7000-8000-000000005000");
    public static readonly Guid BoardAllowancesId = Guid.Parse("0194f700-5000-7000-8000-000000005010");
    public static readonly Guid AdminExpensesId = Guid.Parse("0194f700-5000-7000-8000-000000005100");
    public static readonly Guid FinancialExpensesId = Guid.Parse("0194f700-5000-7000-8000-000000005200");
    public static readonly Guid ProvisionBadDebtsId = Guid.Parse("0194f700-5000-7000-8000-000000005300");

    public static readonly Guid OpeningBalanceJournalId = Guid.Parse("0194f700-9000-7000-8000-000000009000");

    internal static IReadOnlyList<Account> Accounts =>
    [
        .. StandardChartOfAccounts.Accounts.Select(account =>
            CreateAccount(AccountId(account.Code), account.Code, account.Name, account.Type, account.Description))
    ];

    // Matches the fixed IDs above, for example 1010 is 0194f700-1000-7000-8000-000000001010.
    private static Guid AccountId(string code) => Guid.Parse($"0194f700-{code[0]}000-7000-8000-00000000{code}");

    internal static IReadOnlyList<Journal> Journals =>
    [
        CreateJournal(OpeningBalanceJournalId, "OB-001", "Opening Balances Migration", new DateTimeOffset(new DateTime(2025, 12, 31, 23, 59, 59, DateTimeKind.Utc)))
    ];

    internal static IReadOnlyList<JournalLine> JournalLines =>
    [
        CreateJournalLine(Guid.Parse("0194f700-9000-7000-8000-000000009001"), OpeningBalanceJournalId, BankOperatingId, "Opening Bank Balance", 1000000, 0),
        CreateJournalLine(Guid.Parse("0194f700-9000-7000-8000-000000009002"), OpeningBalanceJournalId, ShareCapitalId, "Opening Share Capital", 0, 500000),
        CreateJournalLine(Guid.Parse("0194f700-9000-7000-8000-000000009003"), OpeningBalanceJournalId, RetainedEarningsId, "Opening Retained Earnings", 0, 500000)
    ];

    private static Account CreateAccount(Guid id, string code, string name, AccountType type, string description)
    {
        var account = Account.Create(SeedTenantId, code, name, type, description, SystemUser);
        account.Id = id;
        account.CreatedAt = SeedCreatedAt;
        return account;
    }

    private static Journal CreateJournal(Guid id, string reference, string description, DateTimeOffset date)
    {
        var journal = Journal.Create(SeedTenantId, reference, description, date, SystemUser);
        journal.Id = id;
        journal.CreatedAt = SeedCreatedAt;
        journal.Status = JournalStatus.Posted;
        return journal;
    }

    private static JournalLine CreateJournalLine(Guid id, Guid journalId, Guid accountId, string description, decimal debit, decimal credit)
    {
        var line = JournalLine.Create(SeedTenantId, journalId, accountId, description, debit, credit, SystemUser);
        line.Id = id;
        line.CreatedAt = SeedCreatedAt;
        return line;
    }

    internal static IReadOnlyList<TransactionTypeGlMapping> TransactionTypeGlMappings =>
    [
        CreateMapping(Guid.Parse("0194f700-6000-7000-8000-000000006001"), "LOAN_DISBURSEMENT", "PRODUCT_ACCOUNT", null, "CHANNEL_ACCOUNT", null, "EXPLICIT_GL", LoanAppFeesId, "Loan Disbursement Mapping"),
        CreateMapping(Guid.Parse("0194f700-6000-7000-8000-000000006002"), "LOAN_REPAYMENT", "CHANNEL_ACCOUNT", null, "PRODUCT_ACCOUNT", null, "EXPLICIT_GL", PenaltyIncomeId, "Loan Repayment Mapping"),
        CreateMapping(Guid.Parse("0194f700-6000-7000-8000-000000006003"), "SHARE_PURCHASE", "CHANNEL_ACCOUNT", null, "EXPLICIT_GL", ShareCapitalId, "EXPLICIT_GL", FeeIncomeId, "Share Purchase Mapping"),
        CreateMapping(Guid.Parse("0194f700-6000-7000-8000-000000006004"), "MEMBER_DEPOSIT", "CHANNEL_ACCOUNT", null, "PRODUCT_ACCOUNT", null, "EXPLICIT_GL", FeeIncomeId, "Member Deposit Mapping")
    ];

    private static TransactionTypeGlMapping CreateMapping(Guid id, string typeCode, string debitSource, Guid? debitId, string creditSource, Guid? creditId, string feeSource, Guid? feeId, string description)
    {
        var mapping = new TransactionTypeGlMapping
        {
            TenantId = SeedTenantId,
            TransactionTypeCode = typeCode,
            DebitSideSource = debitSource,
            DebitExplicitGlAccountId = debitId,
            CreditSideSource = creditSource,
            CreditExplicitGlAccountId = creditId,
            FeeSideSource = feeSource,
            FeeExplicitGlAccountId = feeId,
            Description = description,
            CreatedBy = SystemUser,
            CreatedAt = SeedCreatedAt
        };

        mapping.Id = id;
        return mapping;
    }
}
