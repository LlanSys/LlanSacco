namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <summary>Implemented by each context whose records should agree with the ledger.</summary>
public interface ISubledgerBalances
{
    /// <summary>What the context's own records add up to now, one entry per posting subject, including empty ones.</summary>
    Task<IReadOnlyList<SubledgerBalance>> GetAsync(CancellationToken cancellationToken);
}
