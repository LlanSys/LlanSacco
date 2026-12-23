using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Enums;

namespace LS.Application.Features.Loans.LoanProducts;

public sealed class LoanLedgerSubjects : ILedgerSubjects
{
    /// <summary>The module that sends these postings, recorded on each journal.</summary>
    public const string ModuleKey = "loans";

    public const string LoanProduct = "LOAN_PRODUCT";

    public IReadOnlyList<LedgerAccountSubject> Subjects { get; } =
        [new(LoanProduct, "Loan product", AccountType.Asset, InterestType: AccountType.Revenue)];
}
