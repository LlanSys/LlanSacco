using LS.Domain.Features.CheckOff.Contracts;

namespace LS.Application.Features.CheckOff.Ledger;

internal static class EmployerBalances
{
    /// <summary>What each employer owes, leaving out what was reversed; those with nothing posted or paid are absent.</summary>
    public static async Task<IReadOnlyDictionary<Guid, decimal>> GetAsync(
        ICheckOffUnitOfWork unitOfWork, Guid tenantId, Guid? employerId, CancellationToken cancellationToken)
    {
        var posted = await unitOfWork.CheckoffStagingRowRepository.ListAsync(
            q => q.Where(r => r.TenantId == tenantId && r.PostedAmount != 0 && (employerId == null || r.Batch.EmployerId == employerId))
                .GroupBy(r => r.Batch.EmployerId)
                .Select(group => new { EmployerId = group.Key, Total = group.Sum(r => r.PostedAmount - r.ReversedAmount) }),
            cancellationToken)
            .ConfigureAwait(false);

        var paid = await unitOfWork.EmployerPaymentRepository.ListAsync(
            q => q.Where(p => p.TenantId == tenantId && p.ReversedAt == null && (employerId == null || p.EmployerId == employerId))
                .GroupBy(p => p.EmployerId)
                .Select(group => new { EmployerId = group.Key, Total = group.Sum(p => p.Amount) }),
            cancellationToken)
            .ConfigureAwait(false);

        var owed = posted.ToDictionary(total => total.EmployerId, total => total.Total);

        foreach (var total in paid)
        {
            owed[total.EmployerId] = owed.GetValueOrDefault(total.EmployerId) - total.Total;
        }

        return owed;
    }
}
