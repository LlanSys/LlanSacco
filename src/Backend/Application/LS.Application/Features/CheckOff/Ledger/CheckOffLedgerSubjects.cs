using LS.Application.Features.Accounting.Contracts;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Accounting;
using LS.Domain.Features.Accounting.Enums;

namespace LS.Application.Features.CheckOff.Ledger;

public sealed class CheckOffLedgerSubjects : ILedgerSubjects
{
    /// <summary>The module that sends these postings, recorded on each journal.</summary>
    public const string ModuleKey = "checkoff";

    public const string EmployerReceivable = CheckoffPayments.ReceivableSubject;

    public IReadOnlyList<LedgerAccountSubject> Subjects { get; } =
        [new(EmployerReceivable, "Owed by employers", AccountType.Asset, "All employers")];
}
