using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.Membership.Contracts;
using LS.Domain.Features.Membership.Enums;

namespace LS.Application.Features.Membership.Contracts.Implementations;

internal sealed class MemberDirectory(IMembershipUnitOfWork unitOfWork) : IMemberDirectory
{
    private static readonly MemberStatus[] PayingIn = [MemberStatus.Active, MemberStatus.Inactive, MemberStatus.Suspended];

    public async Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(IReadOnlyCollection<Guid> memberIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(memberIds);
        var ids = memberIds.Distinct().ToArray();

        var members = await unitOfWork.MemberRepository.ListAsync(
            q => q.Where(x => ids.Contains(x.Id))
                .Select(x => new { x.Id, Name = x.FirstName + " " + x.LastName }),
            cancellationToken)
            .ConfigureAwait(false);

        return members.ToDictionary(x => x.Id, x => x.Name);
    }

    public async Task<IReadOnlyList<Guid>> SearchAsync(string text, int limit, CancellationToken cancellationToken) =>
        await unitOfWork.MemberRepository.ListAsync(
            q => unitOfWork.MemberRepository
                .WhereAnyContains(q, text, m => m.MemberNumber, m => m.FirstName + " " + m.LastName)
                .OrderBy(m => m.Id)
                .Take(limit)
                .Select(m => m.Id),
            cancellationToken)
            .ConfigureAwait(false);

    public Task<bool> ExistsInTenantAsync(Guid memberId, Guid tenantId, CancellationToken cancellationToken) =>
        unitOfWork.MemberRepository.AnyAsync(member => member.Id == memberId && member.TenantId == tenantId, cancellationToken);

    public Task<bool> CanPayInAsync(Guid memberId, Guid tenantId, CancellationToken cancellationToken) =>
        unitOfWork.MemberRepository.AnyAsync(
            member => member.Id == memberId && member.TenantId == tenantId && PayingIn.Contains(member.Status),
            cancellationToken);

    public async Task<IReadOnlySet<Guid>> GetNonResidentsAsync(Guid tenantId, CancellationToken cancellationToken) =>
        (await unitOfWork.MemberRepository
            .ListAsync(q => q.Where(m => m.TenantId == tenantId && m.IsNonResident).Select(m => m.Id), cancellationToken)
            .ConfigureAwait(false))
            .ToHashSet();

    public async Task<IReadOnlySet<Guid>> GetMembersWhoCanPayInAsync(
        IReadOnlyCollection<Guid> memberIds,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(memberIds);
        var found = new HashSet<Guid>();

        foreach (var ids in memberIds.Distinct().Chunk(500))
        {
            found.UnionWith(await unitOfWork.MemberRepository.ListAsync(
                q => q.Where(m => ids.Contains(m.Id) && m.TenantId == tenantId && PayingIn.Contains(m.Status)).Select(m => m.Id),
                cancellationToken)
                .ConfigureAwait(false));
        }

        return found;
    }
}
