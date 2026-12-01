using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.Membership.Contracts;

namespace LS.Application.Features.Membership.Contracts.Implementations;

internal sealed class MemberDirectory(IMembershipUnitOfWork unitOfWork) : IMemberDirectory
{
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

    public Task<bool> ExistsInTenantAsync(Guid memberId, Guid tenantId, CancellationToken cancellationToken) =>
        unitOfWork.MemberRepository.AnyAsync(member => member.Id == memberId && member.TenantId == tenantId, cancellationToken);
}
