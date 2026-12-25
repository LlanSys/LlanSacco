namespace LS.Application.Features.Banking.Contracts.Interfaces;

/// <summary>
/// Banking-owned resolution of the product a check-off deduction is posted to. A replayed deduction keeps the
/// product of the transaction it already posted, so retries stay idempotent.
/// </summary>
public interface ICheckoffDepositTargets
{
    Task<CheckoffDepositCheck> CheckAsync(Guid tenantId, CancellationToken cancellationToken);

    /// <exception cref="InvalidOperationException">The original account is missing, or there is not exactly one default check-off savings product.</exception>
    Task<Guid> ResolveSavingsProductAsync(Guid tenantId, string reference, CancellationToken cancellationToken);

    /// <exception cref="InvalidOperationException">The original account is missing, or there is not exactly one active share product.</exception>
    Task<Guid> ResolveShareProductAsync(Guid tenantId, string reference, CancellationToken cancellationToken);
}
