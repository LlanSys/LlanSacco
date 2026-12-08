using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;

namespace LS.Application.Features.Banking.Ledger;

/// <summary>Approving a year's savings interest posts on that year's last day, so it should happen before the year is locked.</summary>
public sealed class SavingsInterestLockCheck(IBankingUnitOfWork unitOfWork, ICurrentTenantProvider tenantProvider) : ILedgerLockCheck
{
    public async Task<IReadOnlyList<LedgerLockProblem>> FindProblemsAsync(FinancialYear year, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var start = year.Start;
        var end = year.End;
        var names = (await unitOfWork.SavingsProductRepository.ListAsync(
            q => q.Where(p => p.TenantId == tenantId).Select(p => new { p.Id, p.Name }), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(p => p.Id, p => p.Name);

        var runs = await unitOfWork.SavingsInterestRunRepository.ListAsync(
            q => q.Where(r => r.TenantId == tenantId && r.Year <= year.Year && r.Status != SavingsInterestRunStatus.Cancelled)
                .Select(r => new { r.SavingsProductId, r.Year, r.Status }),
            cancellationToken)
            .ConfigureAwait(false);

        // Locking a year locks the ones before it too, so their interest must not be waiting either.
        var waiting = runs.Where(r => r.Status == SavingsInterestRunStatus.Prepared)
            .Select(r => new LedgerLockProblem(
                $"Savings interest for {r.Year} is waiting for approval: {names.GetValueOrDefault(r.SavingsProductId)}.",
                Blocks: true));

        var earned = await unitOfWork.SavingsInterestAccrualRepository.ListAsync(
            q => q.Where(a => a.TenantId == tenantId && a.AccruedOn >= start && a.AccruedOn <= end && a.Amount > 0)
                .Select(a => a.SavingsProductId)
                .Distinct(),
            cancellationToken)
            .ConfigureAwait(false);

        var prepared = runs.Where(r => r.Year == year.Year).Select(r => r.SavingsProductId).ToHashSet();
        var missing = earned.Where(id => !prepared.Contains(id))
            .Select(id => new LedgerLockProblem(
                $"Members' savings interest for {year.Year} has not been prepared: {names.GetValueOrDefault(id)}.",
                Blocks: false));

        return [.. waiting, .. missing];
    }
}
