using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Deposits.Entities;
using LS.Domain.Features.Banking.Deposits.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Deposits.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Deposits.Commands;

public record DepositToAccountCommand(Guid AccountId, DepositTransactionRequest Request) : IRequest<AppResponse<DepositTransactionResponse>>, INoCacheInvalidation;

internal class DepositToAccountCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    ICurrentTenantProvider tenantProvider,
    IContextEventPublisher<IBankingUnitOfWork> publisher,
    TimeProvider clock,
    IMemberDirectory members)
    : IRequestHandler<DepositToAccountCommand, AppResponse<DepositTransactionResponse>>
{
    public Task<AppResponse<DepositTransactionResponse>> Handle(DepositToAccountCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => DepositAsync(command, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<DepositTransactionResponse>> DepositAsync(
        DepositToAccountCommand command,
        CancellationToken cancellationToken)
    {
        var request = command.Request;
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<DepositTransactionResponse>(AppError.Forbidden("A tenant is required."));
        }

        var account = await unitOfWork.DepositAccountRepository.FindByIdAsync(command.AccountId, cancellationToken).ConfigureAwait(false);

        if (account == null)
        {
            return AppResponses.NotFound<DepositTransactionResponse>("Deposit account not found.");
        }

        if (!account.IsActive)
        {
            return AppResponses.Failure<DepositTransactionResponse>("Cannot deposit into an inactive account.");
        }

        if (!await members.CanPayInAsync(account.MemberId, tenantId, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Failure<DepositTransactionResponse>(BankingErrors.MemberCannotPayIn);
        }

        var product = await unitOfWork.DepositProductRepository.FindByIdAsync(account.DepositProductId, cancellationToken)
            .ConfigureAwait(false);

        if (product == null)
        {
            return AppResponses.NotFound<DepositTransactionResponse>("Deposit product associated with this account not found.");
        }

        var now = clock.GetUtcNow();

        if (request.Amount < product.MinimumDeposit)
        {
            return AppResponses.Failure<DepositTransactionResponse>(
                AppError.BusinessRule($"The minimum deposit for {product.Name} is {product.MinimumDeposit:N2}."));
        }

        var isFunded = await unitOfWork.DepositTransactionRepository
            .AnyAsync(t => t.DepositAccountId == account.Id && t.ReversedAt == null && t.ReversalOfId == null, cancellationToken)
            .ConfigureAwait(false);

        if (product.Type == DepositType.Fixed && isFunded)
        {
            return AppResponses.Failure<DepositTransactionResponse>(
                AppError.BusinessRule("A fixed deposit takes one payment. Open another fixed deposit for more money."));
        }

        if (product.Type == DepositType.Fixed)
        {
            account.MaturityDate = now.AddMonths(product.TermMonths); // the term starts when the money arrives
        }
        else if (now >= account.MaturityDate)
        {
            return AppResponses.Failure<DepositTransactionResponse>(
                AppError.BusinessRule("This deposit has matured. Open a new one to keep saving."));
        }

        account.AccrueInterest(product.InterestRate, DateOnly.FromDateTime(now.UtcDateTime).AddDays(-1));
        account.Balance += request.Amount;

        var transaction = DepositTransaction.Create(
            account.Id,
            DepositTransactionType.Deposit,
            request.Amount,
            account.Balance,
            request.Reference,
            actorProvider.ActorId);

        await unitOfWork.DepositTransactionRepository.CreateAsync(transaction, cancellationToken).ConfigureAwait(false);
        await unitOfWork.DepositAccountRepository.UpdateAsync(account, cancellationToken).ConfigureAwait(false);
        await publisher.PublishAsync(DepositJournals.Deposit(tenantId, product, transaction), cancellationToken).ConfigureAwait(false);

        return AppResponses.Success(
            "Deposit transaction processed successfully.",
            new DepositTransactionResponse(
                transaction.Id,
                transaction.DepositAccountId,
                transaction.Type.ToString(),
                transaction.Amount,
                transaction.BalanceAfter,
                transaction.Reference,
                transaction.CreatedAt));
    }
}
