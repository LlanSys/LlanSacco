using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Enums;

namespace LS.Application.Features.Banking.Ledger;

/// <summary>Members' money: what it is held in, and the interest owed on it.</summary>
public sealed class BankingLedgerSubjects : ILedgerSubjects
{
    /// <summary>The module that sends these postings, recorded on each journal.</summary>
    public const string ModuleKey = "banking";

    public const string SavingsProduct = "SAVINGS_PRODUCT";
    public const string ShareProduct = "SHARE_PRODUCT";
    public const string DepositProduct = "DEPOSIT_PRODUCT";
    public const string InterestPayable = "INTEREST_PAYABLE";
    public const string DividendsPayable = "DIVIDENDS_PAYABLE";
    public const string CurrentAccounts = "CURRENT_ACCOUNTS";
    public const string StatutoryReserve = "STATUTORY_RESERVE";

    public IReadOnlyList<LedgerAccountSubject> Subjects { get; } =
    [
        new(SavingsProduct, "Savings product", AccountType.Liability, InterestType: AccountType.Expense),
        new(DepositProduct, "Deposit product", AccountType.Liability, InterestType: AccountType.Expense),
        new(ShareProduct, "Share product", AccountType.Equity),
        new(InterestPayable, "Interest payable to members", AccountType.Liability, "All products"),
        new(DividendsPayable, "Dividends payable to members", AccountType.Liability, "All shares"),
        new(CurrentAccounts, "FOSA accounts", AccountType.Liability, "All FOSA accounts"),
        new(StatutoryReserve, "Statutory reserve", AccountType.Equity, "The whole organization")
    ];
}
