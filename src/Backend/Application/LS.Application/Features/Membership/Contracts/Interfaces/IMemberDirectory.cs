namespace LS.Application.Features.Membership.Contracts.Interfaces;

/// <summary>Membership-owned lookups other contexts use to show or verify members without reading Membership data.</summary>
public interface IMemberDirectory
{
    /// <summary>"First Last" for each member found; members that are not found are absent from the result.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(IReadOnlyCollection<Guid> memberIds, CancellationToken cancellationToken);

    Task<bool> ExistsInTenantAsync(Guid memberId, Guid tenantId, CancellationToken cancellationToken);
}
