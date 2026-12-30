using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Enums;

namespace LS.Application.Features.Loans.LoanProducts;

public sealed class LoanLedgerSubjects : ILedgerSubjects
{
    /// <summary>The module that sends these postings, recorded on each journal.</summary>
    public const string ModuleKey = "loans";

    public const string LoanProduct = "LOAN_PRODUCT";
    public const string InterestReceivable = "LOAN_INTEREST_RECEIVABLE";

    public IReadOnlyList<LedgerAccountSubject> Subjects { get; } =
    [
        new(LoanProduct, "Loan product", AccountType.Asset, InterestType: AccountType.Revenue),
        new(InterestReceivable, "Loan interest owed by members", AccountType.Asset, "All loans")
    ];
}
