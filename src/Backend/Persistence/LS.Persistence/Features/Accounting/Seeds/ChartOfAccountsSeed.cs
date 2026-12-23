using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using System;
using System.Collections.Generic;

namespace LS.Persistence.Features.Accounting.Seeds;

/// <summary>
/// The first workspace's demo accounts and opening balances. Kept apart from the accounts new workspaces receive, so that
/// changing those never changes the demo's data through a migration.
/// </summary>
internal static class ChartOfAccountsSeed
{
    private static readonly DateTimeOffset SeedCreatedAt = new(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    private static readonly Guid SeedTenantId = new("0194f700-0000-7000-8000-000000000001");
    private const string SystemUser = "System";

    public static readonly Guid BankOperatingId = Guid.Parse("0194f700-1000-7000-8000-000000001010");

    public static readonly Guid ShareCapitalId = Guid.Parse("0194f700-3000-7000-8000-000000003000");
    public static readonly Guid RetainedEarningsId = Guid.Parse("0194f700-3000-7000-8000-000000003100");

    public static readonly Guid OpeningBalanceJournalId = Guid.Parse("0194f700-9000-7000-8000-000000009000");

    internal static IReadOnlyList<Account> Accounts =>
    [
        CreateAccount("1000", "Cash in Hand", AccountType.Asset, "Physical cash at branches"),
        CreateAccount("1010", "Bank Account (Operating)", AccountType.Asset, "Main operating bank account"),
        CreateAccount("1020", "Mobile Money Account (M-Pesa)", AccountType.Asset, "M-Pesa Paybill / Till"),
        CreateAccount("1100", "Normal Loans to Members", AccountType.Asset, "Outstanding principal for normal loans"),
        CreateAccount("1110", "Emergency Loans to Members", AccountType.Asset, "Outstanding principal for emergency loans"),
        CreateAccount("1120", "School Fee Loans to Members", AccountType.Asset, "Outstanding principal for school fee loans"),
        CreateAccount("1130", "Asset Finance Loans to Members", AccountType.Asset, "Outstanding principal for asset finance"),
        CreateAccount("1200", "Interest Receivable from Loans", AccountType.Asset, "Accrued interest not yet paid"),
        CreateAccount("1300", "Accounts Receivable", AccountType.Asset, "Other receivables"),
        CreateAccount("1400", "Property, Plant & Equipment", AccountType.Asset, "Fixed assets"),
        CreateAccount("1410", "Intangible Assets", AccountType.Asset, "Software licenses, etc."),
        CreateAccount("2000", "Member Deposits (BOSA)", AccountType.Liability, "Non-withdrawable member deposits used as multiplier"),
        CreateAccount("2010", "Member Savings (FOSA)", AccountType.Liability, "Withdrawable ordinary savings"),
        CreateAccount("2020", "Fixed Deposits", AccountType.Liability, "Term deposits from members"),
        CreateAccount("2100", "Accounts Payable", AccountType.Liability, "Trade creditors"),
        CreateAccount("2200", "Unallocated Funds", AccountType.Liability, "Suspense account for unverified receipts"),
        CreateAccount("2300", "Statutory Deductions Payable", AccountType.Liability, "PAYE, NSSF, SHIF liabilities"),
        CreateAccount("2400", "Dividends Payable", AccountType.Liability, "Declared but unpaid dividends"),
        CreateAccount("2410", "Interest Payable to Members", AccountType.Liability, "Savings interest earned by members and not yet paid"),
        CreateAccount("2500", "External Borrowings", AccountType.Liability, "Bank loans to the Sacco"),
        CreateAccount("3000", "Share Capital", AccountType.Equity, "Core capital contribution per member"),
        CreateAccount("3100", "Retained Earnings", AccountType.Equity, "Accumulated surpluses"),
        CreateAccount("3200", "Statutory Reserve Fund", AccountType.Equity, "SASRA required 20% of surplus reserve"),
        CreateAccount("4000", "Interest Income from Loans", AccountType.Revenue, "Main interest revenue"),
        CreateAccount("4010", "Interest Income from Investments", AccountType.Revenue, "T-Bills, interbank lending"),
        CreateAccount("4100", "Fee and Commission Income", AccountType.Revenue, "General fees"),
        CreateAccount("4110", "Loan Application Fees", AccountType.Revenue, "Processing fees for loans"),
        CreateAccount("4200", "Penalty Income", AccountType.Revenue, "Late payment penalties"),
        CreateAccount("4300", "Other Operating Income", AccountType.Revenue, "Miscellaneous income"),
        CreateAccount("5000", "Personnel Expenses", AccountType.Expense, "Staff salaries, wages, benefits"),
        CreateAccount("5010", "Board & Committee Allowances", AccountType.Expense, "Governance costs"),
        CreateAccount("5100", "Administrative Expenses", AccountType.Expense, "Rent, utilities, licenses, software"),
        CreateAccount("5200", "Financial Expenses", AccountType.Expense, "Bank charges, interest on borrowing"),
        CreateAccount("5300", "Provision for Bad Debts", AccountType.Expense, "Expected credit loss allowance")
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

    private static Account CreateAccount(string code, string name, AccountType type, string description)
    {
        var account = Account.Create(SeedTenantId, code, name, type, description, SystemUser);
        account.Id = AccountId(code);
        account.CreatedAt = SeedCreatedAt;
        return account;
    }

    private static Journal CreateJournal(Guid id, string reference, string description, DateTimeOffset date)
    {
        var journal = Journal.Create(SeedTenantId, reference, description, date, SystemUser);
        journal.Id = id;
        journal.CreatedAt = SeedCreatedAt;
        journal.Status = JournalStatus.Posted;
        journal.Kind = JournalKind.Opening;
        return journal;
    }

    private static JournalLine CreateJournalLine(Guid id, Guid journalId, Guid accountId, string description, decimal debit, decimal credit)
    {
        var line = JournalLine.Create(SeedTenantId, journalId, accountId, description, debit, credit, SystemUser);
        line.Id = id;
        line.CreatedAt = SeedCreatedAt;
        return line;
    }
}
