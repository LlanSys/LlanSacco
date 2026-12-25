using LS.Application.Features.CheckOff.Ledger;
using LS.Domain.Features.CheckOff.Contracts;
using LS.SharedKernel.Features.CheckOff.Dtos;

namespace LS.Application.Features.CheckOff.Queries.Employers;

internal static class EmployerMapping
{
    /// <summary>One employer, or all of them by name.</summary>
    public static async Task<List<EmployerResponse>> ReadAsync(
        ICheckOffUnitOfWork unitOfWork, Guid tenantId, Guid? employerId, CancellationToken cancellationToken)
    {
        var employers = await unitOfWork.EmployerRepository.ListAsync(
            q => q.Where(e => e.TenantId == tenantId && (employerId == null || e.Id == employerId)).OrderBy(e => e.Name), cancellationToken)
            .ConfigureAwait(false);

        var members = (await unitOfWork.MemberEmploymentRepository.ListAsync(
            q => q.Where(e => e.TenantId == tenantId && e.IsActive && (employerId == null || e.EmployerId == employerId))
                .GroupBy(e => e.EmployerId)
                .Select(group => new { EmployerId = group.Key, Count = group.Count() }),
            cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(count => count.EmployerId, count => count.Count);

        var owed = await EmployerBalances.GetAsync(unitOfWork, tenantId, employerId, cancellationToken).ConfigureAwait(false);

        return employers.ConvertAll(e => new EmployerResponse(
            e.Id,
            e.Name,
            e.ContactPerson,
            e.Email,
            e.PhoneNumber,
            e.IsActive,
            members.GetValueOrDefault(e.Id),
            owed.GetValueOrDefault(e.Id)));
    }
}
