namespace LS.Application.Features.Membership.Contracts.Interfaces;

/// <summary>Membership-owned lookups other contexts use to show or verify members without reading Membership data.</summary>
public interface IMemberDirectory
{
    /// <summary>"First Last" for each member found; members that are not found are absent from the result.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(IReadOnlyCollection<Guid> memberIds, CancellationToken cancellationToken);

    /// <summary>Up to <paramref name="limit"/> members whose name or member number contains the text.</summary>
    Task<IReadOnlyList<Guid>> SearchAsync(string text, int limit, CancellationToken cancellationToken);

    Task<bool> ExistsInTenantAsync(Guid memberId, Guid tenantId, CancellationToken cancellationToken);

    /// <summary>Whether the SACCO may take the member's money: approved, and not closed. Suspended members can still pay in.</summary>
    Task<bool> CanPayInAsync(Guid memberId, Guid tenantId, CancellationToken cancellationToken);

    /// <summary>Every member who is not resident in Kenya for tax.</summary>
    Task<IReadOnlySet<Guid>> GetNonResidentsAsync(Guid tenantId, CancellationToken cancellationToken);

    /// <summary>Those of the given members for whom <see cref="CanPayInAsync"/> is true.</summary>
    Task<IReadOnlySet<Guid>> GetMembersWhoCanPayInAsync(
        IReadOnlyCollection<Guid> memberIds,
        Guid tenantId,
        CancellationToken cancellationToken);
}
