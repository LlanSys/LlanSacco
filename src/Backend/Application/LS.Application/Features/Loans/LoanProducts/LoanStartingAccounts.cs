using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Enums;

namespace LS.Application.Features.Loans.LoanProducts;

/// <summary>The accounts for loans to members.</summary>
public sealed class LoanStartingAccounts : IStartingAccounts
{
    public const string NormalLoans = "1100";
    public const string EmergencyLoans = "1110";
    public const string SchoolFeeLoans = "1120";
    public const string AssetFinanceLoans = "1130";
    public const string InterestReceivable = "1200";
    public const string InterestIncome = "4000";

    public IReadOnlyList<StandardAccount> Accounts { get; } =
    [
        new(NormalLoans, "Normal Loans to Members", AccountType.Asset, "Outstanding principal for normal loans"),
        new(EmergencyLoans, "Emergency Loans to Members", AccountType.Asset, "Outstanding principal for emergency loans"),
        new(SchoolFeeLoans, "School Fee Loans to Members", AccountType.Asset, "Outstanding principal for school fee loans"),
        new(AssetFinanceLoans, "Asset Finance Loans to Members", AccountType.Asset, "Outstanding principal for asset finance"),
        new(InterestReceivable, "Interest Receivable from Loans", AccountType.Asset, "Accrued interest not yet paid"),
        new(InterestIncome, "Interest Income from Loans", AccountType.Revenue, "Main interest revenue"),
        new("4110", "Loan Application Fees", AccountType.Revenue, "Processing fees for loans")
    ];
}
