using LS.Domain.Shared.ValueObjects;

namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <summary>What the organization owns and is worth now.</summary>
public interface ILedgerPosition
{
    Task<LedgerPosition> GetAsync(FinancialYear currentYear, CancellationToken cancellationToken);

    /// <summary>The credits less debits in the accounts these are kept in. An account several of them share counts once.</summary>
    Task<decimal> GetCreditBalanceAsync(IReadOnlyCollection<LedgerSubjectKey> subjects, CancellationToken cancellationToken);
}
