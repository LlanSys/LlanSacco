using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Dividends.Entities;
using LS.Domain.Features.Banking.Dividends.Enums;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.Dividends.Commands;

/// <summary>
/// Adds an approved dividend to members' savings, less withholding tax. It works in batches that each commit on their own, so
/// an interrupted payment can be run again and continues where it stopped.
/// </summary>
public sealed record PayDividendCommand(Guid RunId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class PayDividendCommandHandler(
    IBankingUnitOfWork unitOfWork,
    IContextEventPublisher<IBankingUnitOfWork> publisher,
    ICurrentActorProvider actorProvider,
    TimeProvider timeProvider) : IRequestHandler<PayDividendCommand, AppResponse<bool>>
{
    private const int BatchSize = 200;

    public async Task<AppResponse<bool>> Handle(PayDividendCommand command, CancellationToken cancellationToken)
    {
        var run = await unitOfWork.DividendRunRepository
            .FirstOrDefaultAsync(r => r.Id == command.RunId, cancellationToken)
            .ConfigureAwait(false);

        if (run is null)
        {
            return AppResponses.NotFound<bool>("Dividend not found.");
        }

        if (run.Status != DividendRunStatus.Approved)
        {
            return AppResponses.Conflict<bool>("Only an approved dividend can be paid.");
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

        return AppResponses.Success("Dividend paid to members.", true);
    }

    /// <summary>Returns false once everyone is paid.</summary>
    private async Task<bool> PayBatchAsync(Guid runId, SavingsProduct product, CancellationToken cancellationToken)
    {
        // Every batch updates the run, so two payments at once conflict instead of paying a member twice.
        var run = (await unitOfWork.DividendRunRepository
            .FirstOrDefaultAsync(r => r.Id == runId, cancellationToken)
            .ConfigureAwait(false))!;

        if (run.Status != DividendRunStatus.Approved)
        {
            return false;
        }

        var now = timeProvider.GetUtcNow();
        var allocations = await unitOfWork.DividendAllocationRepository.ListAsync(
            q => q.Where(a => a.DividendRunId == runId && a.PaidAt == null).OrderBy(a => a.Id).Take(BatchSize),
            cancellationToken)
            .ConfigureAwait(false);

        var memberIds = allocations.Select(a => a.MemberId).ToArray();
        var accounts = (await unitOfWork.SavingsAccountRepository
            .ListAsync(q => q.Where(a => a.SavingsProductId == product.Id && memberIds.Contains(a.MemberId)), cancellationToken)
            .ConfigureAwait(false))
            .GroupBy(a => a.MemberId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.IsActive).First());

        foreach (var allocation in allocations)
        {
            await PayAsync(run, product, allocation, accounts.GetValueOrDefault(allocation.MemberId), now, cancellationToken)
                .ConfigureAwait(false);
        }

        if (allocations.Count > 0)
        {
            await publisher.PublishAsync(
                DividendJournals.Paid(
                    run,
                    product,
                    Guid.CreateVersion7(),
                    allocations.Sum(a => a.Dividend),
                    allocations.Sum(a => a.WithholdingTax),
                    now),
                cancellationToken)
                .ConfigureAwait(false);
        }

        var more = allocations.Count == BatchSize;

        if (!more)
        {
            run.Status = DividendRunStatus.Paid;
            run.PaidAt = now;
        }

        await unitOfWork.DividendRunRepository.UpdateAsync(run, cancellationToken).ConfigureAwait(false);
        return more;
    }

    // A member with no account in the product gets one. A closed account is still credited; staff pay it out, as with interest.
    private async Task PayAsync(
        DividendRun run,
        SavingsProduct product,
        DividendAllocation allocation,
        SavingsAccount? existing,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var account = existing ?? SavingsAccount.Create(allocation.MemberId, product.Id, actorProvider.ActorId);
        account.Balance += allocation.Dividend - allocation.WithholdingTax;

        if (existing is null)
        {
            account.TenantId = run.TenantId;
            await unitOfWork.SavingsAccountRepository.CreateAsync(account, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await unitOfWork.SavingsAccountRepository.UpdateAsync(account, cancellationToken).ConfigureAwait(false);
        }

        await AddAsync(SavingsTransactionType.Dividend, allocation.Dividend, $"Dividend for {run.Year}").ConfigureAwait(false);

        if (allocation.WithholdingTax > 0)
        {
            await AddAsync(SavingsTransactionType.WithholdingTax, allocation.WithholdingTax, $"Withholding tax on dividend for {run.Year}")
                .ConfigureAwait(false);
        }

        allocation.PaidAt = now;
        await unitOfWork.DividendAllocationRepository.UpdateAsync(allocation, cancellationToken).ConfigureAwait(false);

        Task AddAsync(SavingsTransactionType type, decimal amount, string notes) =>
            unitOfWork.SavingsTransactionRepository.CreateAsync(
                SavingsTransaction.Create(account.Id, type, amount, notes, $"DIV:{allocation.Id:N}", actorProvider.ActorId),
                cancellationToken);
    }
}
