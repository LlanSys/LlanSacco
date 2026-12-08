using LS.Domain.Features.Accounting.Enums;

namespace LS.Domain.Features.Accounting;

/// <summary>The accounts every workspace starts with. Postings refer to them by code, so never reuse a code.</summary>
public static class StandardChartOfAccounts
{
    public const string CashInHand = "1000";
    public const string Bank = "1010";
    public const string AccountsReceivable = "1300";
    public const string MemberSavings = "2010";
    public const string FixedDeposits = "2020";
    public const string UnallocatedFunds = "2200";
    public const string StatutoryDeductionsPayable = "2300";
    public const string InterestPayable = "2410";
    public const string ShareCapital = "3000";
    public const string FeeIncome = "4100";
    public const string LoanApplicationFees = "4110";
    public const string PenaltyIncome = "4200";
    public const string FinancialExpenses = "5200";

    public static IReadOnlyList<StandardAccount> Accounts { get; } =
    [
        new("1000", "Cash in Hand", AccountType.Asset, "Physical cash at branches"),
        new("1010", "Bank Account (Operating)", AccountType.Asset, "Main operating bank account"),
        new("1020", "Mobile Money Account (M-Pesa)", AccountType.Asset, "M-Pesa Paybill / Till"),
        new("1100", "Normal Loans to Members", AccountType.Asset, "Outstanding principal for normal loans"),
        new("1110", "Emergency Loans to Members", AccountType.Asset, "Outstanding principal for emergency loans"),
        new("1120", "School Fee Loans to Members", AccountType.Asset, "Outstanding principal for school fee loans"),
        new("1130", "Asset Finance Loans to Members", AccountType.Asset, "Outstanding principal for asset finance"),
        new("1200", "Interest Receivable from Loans", AccountType.Asset, "Accrued interest not yet paid"),
        new("1300", "Accounts Receivable", AccountType.Asset, "Other receivables"),
        new("1400", "Property, Plant & Equipment", AccountType.Asset, "Fixed assets"),
        new("1410", "Intangible Assets", AccountType.Asset, "Software licenses, etc."),
        new("2000", "Member Deposits (BOSA)", AccountType.Liability, "Non-withdrawable member deposits used as multiplier"),
        new("2010", "Member Savings (FOSA)", AccountType.Liability, "Withdrawable ordinary savings"),
        new("2020", "Fixed Deposits", AccountType.Liability, "Term deposits from members"),
        new("2100", "Accounts Payable", AccountType.Liability, "Trade creditors"),
        new("2200", "Unallocated Funds", AccountType.Liability, "Suspense account for unverified receipts"),
        new("2300", "Statutory Deductions Payable", AccountType.Liability, "PAYE, NSSF, SHIF liabilities"),
        new("2400", "Dividends Payable", AccountType.Liability, "Declared but unpaid dividends"),
        new("2410", "Interest Payable to Members", AccountType.Liability, "Savings interest earned by members and not yet paid"),
        new("2500", "External Borrowings", AccountType.Liability, "Bank loans to the Sacco"),
        new("3000", "Share Capital", AccountType.Equity, "Core capital contribution per member"),
        new("3100", "Retained Earnings", AccountType.Equity, "Accumulated surpluses"),
        new("3200", "Statutory Reserve Fund", AccountType.Equity, "SASRA required 20% of surplus reserve"),
        new("4000", "Interest Income from Loans", AccountType.Revenue, "Main interest revenue"),
        new("4010", "Interest Income from Investments", AccountType.Revenue, "T-Bills, interbank lending"),
        new("4100", "Fee and Commission Income", AccountType.Revenue, "General fees"),
        new("4110", "Loan Application Fees", AccountType.Revenue, "Processing fees for loans"),
        new("4200", "Penalty Income", AccountType.Revenue, "Late payment penalties"),
        new("4300", "Other Operating Income", AccountType.Revenue, "Miscellaneous income"),
        new("5000", "Personnel Expenses", AccountType.Expense, "Staff salaries, wages, benefits"),
        new("5010", "Board & Committee Allowances", AccountType.Expense, "Governance costs"),
        new("5100", "Administrative Expenses", AccountType.Expense, "Rent, utilities, licenses, software"),
        new("5200", "Financial Expenses", AccountType.Expense, "Bank charges, interest on borrowing"),
        new("5300", "Provision for Bad Debts", AccountType.Expense, "Expected credit loss allowance")
    ];
}
