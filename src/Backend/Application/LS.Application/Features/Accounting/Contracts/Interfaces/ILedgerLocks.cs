namespace LS.Application.Features.Accounting.Contracts.Interfaces;

public interface ILedgerLocks
{
    /// <summary>The last day nothing can be posted on, or null when nothing has ever been locked.</summary>
    Task<DateOnly?> GetLockedThroughAsync(CancellationToken cancellationToken);
}
