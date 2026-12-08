using LS.Domain.Features.Accounting;

namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <summary>Implemented by each feature whose postings have ledger accounts Finance can choose.</summary>
public interface ILedgerSubjects
{
    IReadOnlyList<LedgerAccountSubject> Subjects { get; }
}
