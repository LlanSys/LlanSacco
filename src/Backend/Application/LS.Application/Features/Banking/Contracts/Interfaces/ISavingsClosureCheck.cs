namespace LS.Application.Features.Banking.Contracts.Interfaces;

/// <summary>
/// Something another feature holds against a member that stops their savings account from closing. Features that build
/// on Banking supply these (Loans: an unpaid loan), so Banking never depends on them; with none registered, nothing blocks.
/// </summary>
public interface ISavingsClosureCheck
{
    /// <summary>Returns why the member's savings account cannot close, or <see langword="null"/> when nothing stops it.</summary>
    Task<string?> FindBlockerAsync(Guid tenantId, Guid memberId, CancellationToken cancellationToken);
}
