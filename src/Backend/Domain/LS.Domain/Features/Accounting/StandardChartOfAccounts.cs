using LS.Domain.Features.Accounting.Enums;

namespace LS.Domain.Features.Accounting;

/// <summary>
/// The accounts any organization starts with. Features add their own (see IStartingAccounts in the Accounting application
/// layer). Postings refer to accounts by code, so never reuse a code.
/// </summary>
public static class StandardChartOfAccounts
{
    public const string CashInHand = "1000";
    public const string Bank = "1010";
    public const string AccountsReceivable = "1300";
    public const string UnallocatedFunds = "2200";
    public const string StatutoryDeductionsPayable = "2300";
    public const string RetainedEarnings = "3100";
    public const string FeeIncome = "4100";
    public const string PenaltyIncome = "4200";
    public const string FinancialExpenses = "5200";

    public static IReadOnlyList<StandardAccount> Accounts { get; } =
    [
        new("1000", "Cash in Hand", AccountType.Asset, "Physical cash at branches"),
        new("1010", "Bank Account (Operating)", AccountType.Asset, "Main operating bank account"),
        new("1020", "Mobile Money Account (M-Pesa)", AccountType.Asset, "M-Pesa Paybill / Till"),
        new("1300", "Accounts Receivable", AccountType.Asset, "Other receivables"),
        new("1400", "Property, Plant & Equipment", AccountType.Asset, "Fixed assets"),
        new("1410", "Intangible Assets", AccountType.Asset, "Software licenses, etc."),
        new("2100", "Accounts Payable", AccountType.Liability, "Trade creditors"),
        new("2200", "Unallocated Funds", AccountType.Liability, "Suspense account for unverified receipts"),
        new("2300", "Statutory Deductions Payable", AccountType.Liability, "PAYE, NSSF, SHIF liabilities"),
        new("2500", "External Borrowings", AccountType.Liability, "Loans from banks and other lenders"),
        new("3100", "Retained Earnings", AccountType.Equity, "Accumulated surpluses"),
        new("4010", "Interest Income from Investments", AccountType.Revenue, "T-Bills, interbank lending"),
        new("4100", "Fee and Commission Income", AccountType.Revenue, "General fees"),
        new("4200", "Penalty Income", AccountType.Revenue, "Late payment penalties"),
        new("4300", "Other Operating Income", AccountType.Revenue, "Miscellaneous income"),
        new("5000", "Personnel Expenses", AccountType.Expense, "Staff salaries, wages, benefits"),
        new("5100", "Administrative Expenses", AccountType.Expense, "Rent, utilities, licenses, software"),
        new("5200", "Financial Expenses", AccountType.Expense, "Bank charges, interest on borrowing"),
        new("5300", "Provision for Bad Debts", AccountType.Expense, "Expected credit loss allowance")
    ];
}
