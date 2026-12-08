using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.Ledger.Commands;

/// <summary>Posts member transactions the ledger is missing, dated when they happened. It can be run again safely.</summary>
public sealed record PostPastTransactionsCommand(DateTimeOffset From) : IRequest<AppResponse<int>>, INoCacheInvalidation;

internal sealed class PostPastTransactionsCommandHandler(
    IBankingUnitOfWork unitOfWork,
    PastTransactions pastTransactions,
    IContextEventPublisher<IBankingUnitOfWork> publisher,
    ICurrentTenantProvider tenantProvider,
    ILedgerLocks ledgerLocks) : IRequestHandler<PostPastTransactionsCommand, AppResponse<int>>
{
    private const int BatchSize = 200;

    public async Task<AppResponse<int>> Handle(PostPastTransactionsCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<int>(AppError.Forbidden("A tenant is required."));
        }

        var lockedThrough = await ledgerLocks.GetLockedThroughAsync(cancellationToken).ConfigureAwait(false);

        if (KenyaTime.DateOf(command.From) <= lockedThrough)
        {
            return AppResponses.Failure<int>(
                AppError.BusinessRule($"The books are locked up to {lockedThrough:d MMMM yyyy}. Choose a later day."));
        }

        var missing = await pastTransactions.FindAsync(tenantId, command.From, cancellationToken).ConfigureAwait(false);

        foreach (var batch in missing.OrderBy(t => t.Journal.OccurredAt).Chunk(BatchSize))
        {
            await unitOfWork.ExecuteInTransactionWithRetryAsync(
                async () =>
                {
                    foreach (var transaction in batch)
                    {
                        await publisher.PublishAsync(transaction.Journal, cancellationToken).ConfigureAwait(false);
                    }

                    return true;
                },
                cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        return AppResponses.Success($"{missing.Count} transactions sent to the ledger.", missing.Count);
    }
}
