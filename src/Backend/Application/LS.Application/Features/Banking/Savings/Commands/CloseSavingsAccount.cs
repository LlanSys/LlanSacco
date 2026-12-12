using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Savings.Dtos;
using LS.SharedKernel.Features.Banking.Savings.Events;
using MediatR;

namespace LS.Application.Features.Banking.Savings.Commands;

/// <summary>
/// Pays the member everything in the account and closes it. The account still earns the year's interest for the days it held
/// money. That interest is added after the year ends, and running this again pays it out.
/// </summary>
public sealed record CloseSavingsAccountCommand(Guid AccountId, CloseSavingsAccountRequest Request)
    : IRequest<AppResponse<decimal>>, INoCacheInvalidation;

internal sealed class CloseSavingsAccountCommandHandler(
    IBankingUnitOfWork unitOfWork,
    IEnumerable<ISavingsClosureCheck> closureChecks,
    IContextEventPublisher<IBankingUnitOfWork> publisher,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider) : IRequestHandler<CloseSavingsAccountCommand, AppResponse<decimal>>
{
    public Task<AppResponse<decimal>> Handle(CloseSavingsAccountCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => CloseAsync(command, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<decimal>> CloseAsync(CloseSavingsAccountCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<decimal>(AppError.Forbidden("A tenant is required."));
        }

        var account = await unitOfWork.SavingsAccountRepository.FindByIdAsync(command.AccountId, cancellationToken).ConfigureAwait(false);

        if (account is null)
        {
            return AppResponses.NotFound<decimal>("Savings account not found.");
        }

        if (!account.IsActive && account.Balance == 0)
        {
            return AppResponses.Conflict<decimal>("The account is already closed and empty.");
        }

        if (account.Balance < 0)
        {
            return AppResponses.Failure<decimal>(AppError.BusinessRule("The account is overdrawn. Correct it before closing it."));
        }

        if (account.LockedFunds > 0)
        {
            return AppResponses.Failure<decimal>(
                AppError.BusinessRule("Part of the balance guarantees a loan. Release the guarantee before closing the account."));
        }

        foreach (var check in closureChecks)
        {
            var blocker = await check.FindBlockerAsync(tenantId, account.MemberId, cancellationToken).ConfigureAwait(false);

            if (blocker is not null)
            {
                return AppResponses.Failure<decimal>(AppError.BusinessRule(blocker));
            }
        }

        var product = await unitOfWork.SavingsProductRepository
            .FirstOrDefaultAsync(p => p.Id == account.SavingsProductId, cancellationToken)
            .ConfigureAwait(false);

        if (product is null)
        {
            return AppResponses.NotFound<decimal>("Savings product not found.");
        }

        var paid = account.Balance;

        if (paid > 0)
        {
            var transaction = SavingsTransaction.Create(
                account.Id,
                SavingsTransactionType.Withdrawal,
                paid,
                $"Account closed: {command.Request.Reason.Trim()}",
                null,
                actorProvider.ActorId);

            await unitOfWork.SavingsTransactionRepository.CreateAsync(transaction, cancellationToken).ConfigureAwait(false);
            await publisher.PublishAsync(
                new SavingsWithdrawnIntegrationEvent(account.MemberId, account.Id, product.Id, paid, string.Empty, 0)
                {
                    TenantId = tenantId,
                    TransactionId = transaction.Id,
                    OccurredAt = transaction.CreatedAt
                },
                cancellationToken)
                .ConfigureAwait(false);

            await publisher.PublishAsync(SavingsJournals.Withdrawal(tenantId, product, transaction, 0), cancellationToken)
                .ConfigureAwait(false);
        }

        account.Balance = 0;
        account.IsActive = false;
        await unitOfWork.SavingsAccountRepository.UpdateAsync(account, cancellationToken).ConfigureAwait(false);
        return AppResponses.Success($"Account closed. {paid:N2} paid to the member.", paid);
    }
}
