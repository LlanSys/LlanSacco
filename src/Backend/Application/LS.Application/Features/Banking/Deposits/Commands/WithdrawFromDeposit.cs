using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Deposits.Entities;
using LS.Domain.Features.Banking.Deposits.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Deposits.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Deposits.Commands;

public record WithdrawFromDepositCommand(Guid AccountId, DepositTransactionRequest Request) : IRequest<AppResponse<DepositTransactionResponse>>, INoCacheInvalidation;

internal class WithdrawFromDepositCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    ICurrentTenantProvider tenantProvider,
    IContextEventPublisher<IBankingUnitOfWork> publisher,
    TimeProvider clock)
    : IRequestHandler<WithdrawFromDepositCommand, AppResponse<DepositTransactionResponse>>
{
    public Task<AppResponse<DepositTransactionResponse>> Handle(WithdrawFromDepositCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => WithdrawAsync(command, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<DepositTransactionResponse>> WithdrawAsync(
        WithdrawFromDepositCommand command,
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
            return AppResponses.Failure<DepositTransactionResponse>("Cannot withdraw from an inactive account.");
        }

        if (account.Balance < request.Amount)
        {
            return AppResponses.Failure<DepositTransactionResponse>("Insufficient balance for withdrawal.");
        }

        var product = await unitOfWork.DepositProductRepository.FindByIdAsync(account.DepositProductId, cancellationToken)
            .ConfigureAwait(false);

        if (product == null)
        {
            return AppResponses.NotFound<DepositTransactionResponse>("Deposit product associated with this account not found.");
        }

        var now = clock.GetUtcNow();
        var isEarly = now < account.MaturityDate;
        var penalty = isEarly && product.PenaltyStrategy == EarlyWithdrawalPenaltyStrategy.FlatPercentage
            ? Math.Round(request.Amount * ((product.FlatPenaltyRate ?? 0) / 100m), 2)
            : 0;

        // Reject before changing the tracked account.
        if (account.Balance - penalty < request.Amount)
        {
            return AppResponses.Failure<DepositTransactionResponse>("Insufficient balance for withdrawal after early withdrawal penalties.");
        }

        var withdrawalId = Guid.CreateVersion7();
        account.AccrueInterest(product.InterestRate, DateOnly.FromDateTime(now.UtcDateTime).AddDays(-1));

        if (penalty > 0)
        {
            account.Balance -= penalty;
            await RecordPenaltyAsync(account, penalty, "Early Withdrawal Flat Penalty", withdrawalId, null, cancellationToken).ConfigureAwait(false);
        }
        else if (isEarly && KeptInterestShare(product) is { } share)
        {
            await ForfeitInterestAsync(tenantId, product, account, share, withdrawalId, now, cancellationToken).ConfigureAwait(false);
        }

        account.Balance -= request.Amount;

        var transaction = DepositTransaction.Create(
            account.Id,
            DepositTransactionType.Withdrawal,
            request.Amount,
            account.Balance,
            request.Reference,
            actorProvider.ActorId);

        transaction.Id = withdrawalId;

        await unitOfWork.DepositTransactionRepository.CreateAsync(transaction, cancellationToken).ConfigureAwait(false);
        await unitOfWork.DepositAccountRepository.UpdateAsync(account, cancellationToken).ConfigureAwait(false);
        await publisher.PublishAsync(DepositJournals.Withdrawal(tenantId, product, transaction, penalty), cancellationToken)
            .ConfigureAwait(false);

        return AppResponses.Success(
            "Withdrawal processed successfully.",
            new DepositTransactionResponse(
                transaction.Id,
                transaction.DepositAccountId,
                transaction.Type.ToString(),
                transaction.Amount,
                transaction.BalanceAfter,
                transaction.Reference,
                transaction.CreatedAt));
    }

    /// <summary>The part of the accrued interest the member keeps, or null when the product forfeits none.</summary>
    private static decimal? KeptInterestShare(DepositProduct product) => product.PenaltyStrategy switch
    {
        EarlyWithdrawalPenaltyStrategy.InterestForfeiture when product.InterestForfeiturePercentage is { } percentage =>
            1 - (percentage / 100m),
        EarlyWithdrawalPenaltyStrategy.ProRataInterestReduction when product.ProRataReducedInterestRate is { } rate && product.InterestRate > 0 =>
            rate / product.InterestRate,
        _ => null
    };

    private async Task ForfeitInterestAsync(
        Guid tenantId,
        DepositProduct product,
        DepositAccount account,
        decimal keptShare,
        Guid withdrawalId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var kept = Math.Round(account.AccruedInterest * keptShare, 4);
        var forfeited = account.AccruedInterest - kept;
        account.AccruedInterest = kept;

        // The deposit itself is unchanged, so the transaction carries no amount.
        await RecordPenaltyAsync(account, 0, $"Early Withdrawal Interest Forfeiture: {forfeited}", withdrawalId, forfeited, cancellationToken).ConfigureAwait(false);

        var change = account.TakeUnpostedInterest();

        if (change != 0)
        {
            await publisher.PublishAsync(DepositJournals.InterestChanged(tenantId, product.Id, change, now), cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private Task RecordPenaltyAsync(
        DepositAccount account,
        decimal amount,
        string reference,
        Guid withdrawalId,
        decimal? interestForfeited,
        CancellationToken cancellationToken) =>
        unitOfWork.DepositTransactionRepository.CreateAsync(
            DepositTransaction.Create(
                account.Id,
                DepositTransactionType.Penalty,
                amount,
                account.Balance,
                reference,
                actorProvider.ActorId,
                withdrawalId,
                interestForfeited),
            cancellationToken);
}
