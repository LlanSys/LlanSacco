using LS.Domain.Shared.ValueObjects;

namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <summary>Implemented by contexts that may still have work to post in a finished year.</summary>
public interface ILedgerLockCheck
{
    Task<IReadOnlyList<LedgerLockProblem>> FindProblemsAsync(FinancialYear year, CancellationToken cancellationToken);
}
