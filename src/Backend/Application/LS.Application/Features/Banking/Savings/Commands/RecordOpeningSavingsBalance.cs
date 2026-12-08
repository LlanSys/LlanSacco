using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Savings;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.Banking.Savings.Commands;

/// <summary>
/// Loads a member's savings balance carried over from the legacy book at cutover. It publishes no ledger event: the
/// opening journal carries the general-ledger effect. Idempotent by <paramref name="Reference"/>.
/// </summary>
public sealed record RecordOpeningSavingsBalanceCommand(
    Guid MemberId,
    Guid SavingsProductId,
    decimal Amount,
    DateTimeOffset Cutoff,
    string Reference) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class RecordOpeningSavingsBalanceCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider)
    : IRequestHandler<RecordOpeningSavingsBalanceCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(RecordOpeningSavingsBalanceCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        var prior = await unitOfWork.SavingsTransactionRepository.FirstOrDefaultAsync(
            t => t.TenantId == tenantId && t.Type == SavingsTransactionType.Opening && t.ExternalReferenceId == request.Reference,
            cancellationToken)
            .ConfigureAwait(false);

        if (prior is not null)
        {
            var priorAccount = await unitOfWork.SavingsAccountRepository.FirstOrDefaultAsync(
                a => a.TenantId == tenantId && a.Id == prior.SavingsAccountId, cancellationToken)
                .ConfigureAwait(false);

            return priorAccount is not null && priorAccount.MemberId == request.MemberId
                && priorAccount.SavingsProductId == request.SavingsProductId && prior.Amount == request.Amount
                ? AppResponses.Success(priorAccount.Id)
                : AppResponses.Conflict<Guid>("This opening reference is already associated with different savings details.");
        }

        var product = await unitOfWork.SavingsProductRepository.FirstOrDefaultAsync(
            p => p.TenantId == tenantId && p.Id == request.SavingsProductId, cancellationToken)
            .ConfigureAwait(false);

        if (product is null)
        {
            return AppResponses.NotFound<Guid>("Savings product not found.");
        }

        var account = await unitOfWork.SavingsAccountRepository.FirstOrDefaultAsync(
            a => a.TenantId == tenantId && a.MemberId == request.MemberId && a.SavingsProductId == request.SavingsProductId,
            cancellationToken)
            .ConfigureAwait(false);

        var isNew = account is null;

        if (account is not null)
        {
            // The opening balance must be the account's first entry, or later activity would be counted twice.
            var hasActivity = account.Balance != 0 || await unitOfWork.SavingsTransactionRepository.FirstOrDefaultAsync(
                t => t.SavingsAccountId == account.Id, cancellationToken)
                .ConfigureAwait(false) is not null;

            if (hasActivity)
            {
                return AppResponses.Conflict<Guid>("The savings account already has activity; an opening balance must be its first entry.");
            }
        }

        var actor = actorProvider.ActorId;
        account ??= SavingsAccount.Create(request.MemberId, request.SavingsProductId, actor);
        account.TenantId = tenantId;
        account.Balance = request.Amount;

        var transaction = SavingsTransaction.Create(
            account.Id,
            SavingsTransactionType.Opening,
            request.Amount,
            $"Opening balance at cutover {request.Cutoff:yyyy-MM-dd}",
            request.Reference,
            actor);

        // However late it is loaded, the balance earns from the day after the cutover.
        transaction.EffectiveAt = SavingsInterestMath.EndOfDay(SavingsInterestMath.KenyaDate(request.Cutoff));

        if (isNew)
        {
            await unitOfWork.SavingsAccountRepository.CreateAsync(account, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await unitOfWork.SavingsAccountRepository.UpdateAsync(account, cancellationToken).ConfigureAwait(false);
        }

        await unitOfWork.SavingsTransactionRepository.CreateAsync(transaction, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success(account.Id);
    }
}
