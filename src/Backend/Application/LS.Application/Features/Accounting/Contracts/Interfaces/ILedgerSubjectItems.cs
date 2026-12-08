namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <summary>Implemented by each feature with items, such as products, that have their own ledger accounts.</summary>
public interface ILedgerSubjectItems
{
    /// <summary>The feature's items, including inactive ones.</summary>
    Task<IReadOnlyList<LedgerSubjectItem>> ListAsync(CancellationToken cancellationToken);
}
