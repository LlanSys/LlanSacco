namespace LS.Application.Features.Accounting.Contracts.Interfaces;

public interface ILedgerAccountLinks
{
    /// <summary>
    /// Links each subject that has no ledger accounts yet. Existing links are kept, and a link whose accounts are
    /// missing, inactive or of the wrong type is skipped.
    /// </summary>
    Task AddMissingAsync(IReadOnlyCollection<LedgerAccountLink> links, CancellationToken cancellationToken);
}
