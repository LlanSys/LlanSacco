using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Shares.Entities;
using LS.Domain.Features.Banking.Shares.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Banking.Shares.Commands;

/// <summary>
/// Loads a member's share holding carried over from the legacy book at cutover, at its legacy book value. It publishes
/// no ledger event. Idempotent by <paramref name="Reference"/>; the holding must be the account's first entry.
/// </summary>
public sealed record RecordOpeningShareHoldingCommand(
    Guid MemberId,
    Guid ShareProductId,
    int NumberOfShares,
    decimal BookValue,
    DateTimeOffset Cutoff,
    string Reference) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class RecordOpeningShareHoldingCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider)
    : IRequestHandler<RecordOpeningShareHoldingCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(RecordOpeningShareHoldingCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        var prior = await unitOfWork.ShareTransactionRepository.FirstOrDefaultAsync(
            t => t.TenantId == tenantId && t.TransactionType == ShareTransactionType.Opening && t.ReferenceNumber == request.Reference,
            cancellationToken).ConfigureAwait(false);
        if (prior is not null)
        {
            var priorAccount = await unitOfWork.ShareAccountRepository.FirstOrDefaultAsync(
                a => a.TenantId == tenantId && a.Id == prior.ShareAccountId, cancellationToken).ConfigureAwait(false);
            return priorAccount is not null && priorAccount.MemberId == request.MemberId
                && priorAccount.ShareProductId == request.ShareProductId
                && prior.NumberOfShares == request.NumberOfShares && prior.TotalAmount == request.BookValue
                ? AppResponses.Success(priorAccount.Id)
                : AppResponses.Conflict<Guid>("This opening reference is already associated with a different share holding.");
        }

        var product = await unitOfWork.ShareProductRepository.FirstOrDefaultAsync(
            p => p.TenantId == tenantId && p.Id == request.ShareProductId, cancellationToken).ConfigureAwait(false);
        if (product is null)
        {
            return AppResponses.NotFound<Guid>("Share product not found.");
        }

        var account = await unitOfWork.ShareAccountRepository.FirstOrDefaultAsync(
            a => a.TenantId == tenantId && a.MemberId == request.MemberId && a.ShareProductId == request.ShareProductId,
            cancellationToken).ConfigureAwait(false);
        var isNew = account is null;
        if (account is not null && (account.TotalShares != 0 || account.TotalValue != 0))
        {
            return AppResponses.Conflict<Guid>("The share account already has a holding; an opening holding must be its first entry.");
        }

        var actor = actorProvider.ActorId;
        account ??= ShareAccount.Create(request.MemberId, request.ShareProductId, actor);
        account.TenantId = tenantId;
        account.RecordOpeningHolding(request.NumberOfShares, request.BookValue, actor);

        var transaction = ShareTransaction.CreateOpening(account.Id, request.NumberOfShares, request.BookValue, request.Cutoff, request.Reference, actor);
        transaction.TenantId = tenantId;

        if (isNew)
        {
            await unitOfWork.ShareAccountRepository.CreateAsync(account, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await unitOfWork.ShareAccountRepository.UpdateAsync(account, cancellationToken).ConfigureAwait(false);
        }

        await unitOfWork.ShareTransactionRepository.CreateAsync(transaction, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success(account.Id);
    }
}
