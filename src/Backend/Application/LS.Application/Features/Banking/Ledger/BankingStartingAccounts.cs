using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Enums;

namespace LS.Application.Features.Banking.Ledger;

/// <summary>The accounts for members' savings, deposits and shares, and for running a SACCO.</summary>
public sealed class BankingStartingAccounts : IStartingAccounts
{
    public const string NonWithdrawableDeposits = "2000";
    public const string MemberSavings = "2010";
    public const string FixedDeposits = "2020";
    public const string DividendsPayable = "2400";
    public const string InterestPayable = "2410";
    public const string ShareCapital = "3000";
    public const string StatutoryReserve = "3200";

    public IReadOnlyList<StandardAccount> Accounts { get; } =
    [
        new(NonWithdrawableDeposits, "Member Deposits (BOSA)", AccountType.Liability, "Non-withdrawable member deposits used as multiplier"),
        new(MemberSavings, "Member Savings (FOSA)", AccountType.Liability, "Withdrawable ordinary savings"),
        new(FixedDeposits, "Fixed Deposits", AccountType.Liability, "Term deposits from members"),
        new(DividendsPayable, "Dividends Payable", AccountType.Liability, "Declared but unpaid dividends"),
        new(InterestPayable, "Interest Payable to Members", AccountType.Liability, "Savings interest earned by members and not yet paid", IsAddedLater: true),
        new(ShareCapital, "Share Capital", AccountType.Equity, "Core capital contribution per member"),
        new(StatutoryReserve, "Statutory Reserve Fund", AccountType.Equity, "SASRA required 20% of surplus reserve"),
        new("5010", "Board & Committee Allowances", AccountType.Expense, "Governance costs")
    ];
}
