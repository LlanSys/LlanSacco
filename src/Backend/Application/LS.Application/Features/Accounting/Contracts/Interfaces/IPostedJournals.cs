namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <summary>Accounting-owned lookup of what the ledger already holds.</summary>
public interface IPostedJournals
{
    /// <summary>The given journal references that the ledger already has.</summary>
    Task<IReadOnlySet<string>> FindAsync(IReadOnlyCollection<string> references, CancellationToken cancellationToken);
}
