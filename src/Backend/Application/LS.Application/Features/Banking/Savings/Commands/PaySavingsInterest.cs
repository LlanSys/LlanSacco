using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Savings.Events;
using MediatR;

namespace LS.Application.Features.Banking.Savings.Commands;

/// <summary>
/// Adds approved interest to members' savings, less withholding tax. It works in batches that each commit on their own, so an
/// interrupted payment can be run again and continues where it stopped.
/// </summary>
public sealed record PaySavingsInterestCommand(Guid RunId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class PaySavingsInterestCommandHandler(
    IBankingUnitOfWork unitOfWork,
    IContextEventPublisher<IBankingUnitOfWork> publisher,
    ICurrentActorProvider actorProvider,
    TimeProvider timeProvider) : IRequestHandler<PaySavingsInterestCommand, AppResponse<bool>>
{
    private const int BatchSize = 200;

    public async Task<AppResponse<bool>> Handle(PaySavingsInterestCommand command, CancellationToken cancellationToken)
    {
        var run = await unitOfWork.SavingsInterestRunRepository
            .FirstOrDefaultAsync(r => r.Id == command.RunId, cancellationToken)
            .ConfigureAwait(false);

        if (run is null)
        {
            return AppResponses.NotFound<bool>("Interest not found.");
        }

        if (run.Status != SavingsInterestRunStatus.Approved)
        {
            return AppResponses.Conflict<bool>("Only approved interest can be paid.");
        }

        var product = await unitOfWork.SavingsProductRepository
            .FirstOrDefaultAsync(p => p.Id == run.SavingsProductId, cancellationToken)
            .ConfigureAwait(false);

        if (product is null)
        {
            return AppResponses.NotFound<bool>("Savings product not found.");
        }

        bool more;

        do
        {
            more = await unitOfWork.ExecuteInTransactionWithRetryAsync(
                () => PayBatchAsync(run.Id, product, cancellationToken),
                cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }
        while (more);

        return AppResponses.Success("Interest paid to members.", true);
    }

    /// <summary>Returns false once everyone is paid.</summary>
    private async Task<bool> PayBatchAsync(Guid runId, SavingsProduct product, CancellationToken cancellationToken)
    {
        // Every batch updates the run, so two payments at once conflict instead of paying a member twice.
        var run = (await unitOfWork.SavingsInterestRunRepository
            .FirstOrDefaultAsync(r => r.Id == runId, cancellationToken)
            .ConfigureAwait(false))!;

        if (run.Status != SavingsInterestRunStatus.Approved)
        {
            return false;
        }

        var now = timeProvider.GetUtcNow();
        var allocations = await unitOfWork.SavingsInterestAllocationRepository.ListAsync(
            q => q.Where(a => a.SavingsInterestRunId == runId && a.PaidAt == null).OrderBy(a => a.Id).Take(BatchSize),
            cancellationToken)
            .ConfigureAwait(false);

        var accountIds = allocations.Select(a => a.SavingsAccountId).ToArray();
        var accounts = (await unitOfWork.SavingsAccountRepository
            .ListAsync(q => q.Where(a => accountIds.Contains(a.Id)), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(a => a.Id);

        foreach (var allocation in allocations)
        {
            await PayAsync(run, product, allocation, accounts[allocation.SavingsAccountId], now, cancellationToken).ConfigureAwait(false);
        }

        if (allocations.Count > 0)
        {
            await publisher.PublishAsync(
                SavingsJournals.InterestPaid(
                    run.TenantId,
                    product,
                    run.Year,
                    Guid.CreateVersion7(),
                    allocations.Sum(a => a.Interest),
                    allocations.Sum(a => a.WithholdingTax),
                    now),
                cancellationToken)
                .ConfigureAwait(false);
        }

        var more = allocations.Count == BatchSize;

        if (!more)
        {
            run.Status = SavingsInterestRunStatus.Paid;
            run.PaidAt = now;
        }

        await unitOfWork.SavingsInterestRunRepository.UpdateAsync(run, cancellationToken).ConfigureAwait(false);
        return more;
    }

    private async Task PayAsync(
        SavingsInterestRun run,
        SavingsProduct product,
        SavingsInterestAllocation allocation,
        SavingsAccount account,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var reference = $"YINT:{allocation.Id:N}";
        var interest = SavingsTransaction.Create(
            account.Id,
            SavingsTransactionType.Interest,
            allocation.Interest,
            $"Interest for {run.Year}",
            reference,
            actorProvider.ActorId);

        await unitOfWork.SavingsTransactionRepository.CreateAsync(interest, cancellationToken).ConfigureAwait(false);

        if (allocation.WithholdingTax > 0)
        {
            var tax = SavingsTransaction.Create(
                account.Id,
                SavingsTransactionType.WithholdingTax,
                allocation.WithholdingTax,
                $"Withholding tax on interest for {run.Year}",
                reference,
                actorProvider.ActorId);

            await unitOfWork.SavingsTransactionRepository.CreateAsync(tax, cancellationToken).ConfigureAwait(false);
        }

        account.Balance += allocation.Interest - allocation.WithholdingTax;
        allocation.PaidAt = now;
        await unitOfWork.SavingsAccountRepository.UpdateAsync(account, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SavingsInterestAllocationRepository.UpdateAsync(allocation, cancellationToken).ConfigureAwait(false);
        await publisher.PublishAsync(
            new SavingsInterestAppliedIntegrationEvent(account.MemberId, account.Id, product.Id, allocation.Interest)
            {
                TenantId = run.TenantId,
                TransactionId = interest.Id,
                OccurredAt = now
            },
            cancellationToken)
            .ConfigureAwait(false);
    }
}
