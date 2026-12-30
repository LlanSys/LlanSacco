using LS.Domain.Features.Loans;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Shared.ValueObjects;

namespace LS.Application.Features.Loans.LoanAccounts;

/// <summary>Reads the instalments and payments of loans. What it returns is not tracked, so working on it saves nothing.</summary>
internal static class LoanAccountReader
{
    public static async Task<LoanAccount> ReadAsync(ILoansUnitOfWork unitOfWork, LoanApplication loan, CancellationToken cancellationToken) =>
        (await ReadAsync(unitOfWork, [loan], cancellationToken).ConfigureAwait(false))[loan.Id];

    /// <summary>The account of each loan, by the loan's identity.</summary>
    public static async Task<IReadOnlyDictionary<Guid, LoanAccount>> ReadAsync(
        ILoansUnitOfWork unitOfWork, IReadOnlyCollection<LoanApplication> loans, CancellationToken cancellationToken)
    {
        var ids = loans.Select(loan => loan.Id).ToArray();
        var instalments = (await unitOfWork.LoanRepaymentScheduleRepository
            .ListAsync(q => q.Where(s => ids.Contains(s.LoanApplicationId) && s.CancelledAt == null), cancellationToken)
            .ConfigureAwait(false))
            .ToLookup(instalment => instalment.LoanApplicationId);

        var repayments = (await unitOfWork.LoanRepaymentRepository
            .ListAsync(q => q.Where(r => ids.Contains(r.LoanApplicationId) && r.ReversedAt == null), cancellationToken)
            .ConfigureAwait(false))
            .ToLookup(repayment => repayment.LoanApplicationId);

        var instalmentIds = instalments.SelectMany(group => group).Select(instalment => instalment.Id).ToArray();
        var allocations = instalmentIds.Length == 0
            ? Enumerable.Empty<LoanRepaymentAllocation>().ToLookup(allocation => allocation.LoanRepaymentId)
            : (await unitOfWork.LoanRepaymentAllocationRepository
                .ListAsync(q => q.Where(a => instalmentIds.Contains(a.LoanRepaymentScheduleId)), cancellationToken)
                .ConfigureAwait(false))
                .ToLookup(allocation => allocation.LoanRepaymentId);

        return loans.ToDictionary(
            loan => loan.Id,
            loan => new LoanAccount(
                loan,
                instalments[loan.Id],
                [.. repayments[loan.Id]],
                repayments[loan.Id].SelectMany(repayment => allocations[repayment.Id])));
    }

    /// <summary>The loans with interest or principal that falls due by <paramref name="through"/> and is not charged yet.</summary>
    public static async Task<IReadOnlyList<Guid>> ListUnchargedAsync(
        ILoansUnitOfWork unitOfWork, Guid tenantId, DateOnly through, CancellationToken cancellationToken)
    {
        var end = KenyaTime.EndOf(through);
        var notPaidOut = LoanStatuses.NotPaidOut;
        var candidates = await unitOfWork.LoanApplicationRepository.ListAsync(
            q => q.Where(loan => loan.TenantId == tenantId && loan.OutstandingPrincipal > 0 && !notPaidOut.Contains(loan.Status))
                .Where(loan => loan.Schedules.Any(s => s.CancelledAt == null)
                    && (loan.Schedules.Any(s => s.CancelledAt == null && s.ChargedOn == null && s.DueDate <= end)
                        || !loan.Schedules.Any(s => s.CancelledAt == null && s.ChargedOn == null)))
                .OrderBy(loan => loan.Id),
            cancellationToken)
            .ConfigureAwait(false);

        if (candidates.Count == 0)
        {
            return [];
        }

        // A loan past its last planned instalment is charged monthly, so its next date has to be worked out.
        var accounts = await ReadAsync(unitOfWork, candidates, cancellationToken).ConfigureAwait(false);
        return [.. candidates.Select(loan => loan.Id).Where(id => accounts[id].NextDueOn <= through)];
    }
}
