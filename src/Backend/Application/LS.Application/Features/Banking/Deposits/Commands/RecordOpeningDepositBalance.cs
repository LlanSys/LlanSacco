using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Deposits.Entities;
using LS.Domain.Features.Banking.Deposits.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Banking.Deposits.Commands;

/// <summary>
/// Opens a fixed or recurring deposit carried over from the legacy book at cutover, with its principal, accrued
/// interest and original maturity. It publishes no ledger event. Idempotent by <paramref name="Reference"/>; a member
/// may hold several deposit accounts per product, so the reference, not the account, identifies the opening.
/// </summary>
public sealed record RecordOpeningDepositBalanceCommand(
    Guid MemberId,
    Guid DepositProductId,
    decimal Principal,
    decimal AccruedInterest,
    DateTimeOffset MaturityDate,
    DateTimeOffset Cutoff,
    string Reference) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class RecordOpeningDepositBalanceCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider)
    : IRequestHandler<RecordOpeningDepositBalanceCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(RecordOpeningDepositBalanceCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        var prior = await unitOfWork.DepositTransactionRepository.FirstOrDefaultAsync(
            t => t.TenantId == tenantId && t.Type == DepositTransactionType.Opening && t.Reference == request.Reference,
            cancellationToken)
            .ConfigureAwait(false);

        if (prior is not null)
        {
            var priorAccount = await unitOfWork.DepositAccountRepository.FirstOrDefaultAsync(
                a => a.TenantId == tenantId && a.Id == prior.DepositAccountId, cancellationToken)
                .ConfigureAwait(false);

            return priorAccount is not null && priorAccount.MemberId == request.MemberId
                && priorAccount.DepositProductId == request.DepositProductId && prior.Amount == request.Principal
                && priorAccount.AccruedInterest == request.AccruedInterest && priorAccount.MaturityDate == request.MaturityDate
                ? AppResponses.Success(priorAccount.Id)
                : AppResponses.Conflict<Guid>("This opening reference is already associated with different deposit details.");
        }

        var product = await unitOfWork.DepositProductRepository.FirstOrDefaultAsync(
            p => p.TenantId == tenantId && p.Id == request.DepositProductId, cancellationToken)
            .ConfigureAwait(false);

        if (product is null)
        {
            return AppResponses.NotFound<Guid>("Deposit product not found.");
        }

        var actor = actorProvider.ActorId;
        var account = DepositAccount.Create(request.MemberId, request.DepositProductId, request.MaturityDate, actor);
        account.TenantId = tenantId;
        account.Balance = request.Principal;
        account.AccruedInterest = request.AccruedInterest;
        account.InterestInLedger = request.AccruedInterest; // the opening journal covers it
        account.LastInterestAccruedOn = DateOnly.FromDateTime(request.Cutoff.UtcDateTime);

        var transaction = DepositTransaction.Create(
            account.Id,
            DepositTransactionType.Opening,
            request.Principal,
            request.Principal,
            request.Reference,
            actor);

        transaction.TenantId = tenantId;

        await unitOfWork.DepositAccountRepository.CreateAsync(account, cancellationToken).ConfigureAwait(false);
        await unitOfWork.DepositTransactionRepository.CreateAsync(transaction, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success(account.Id);
    }
}
