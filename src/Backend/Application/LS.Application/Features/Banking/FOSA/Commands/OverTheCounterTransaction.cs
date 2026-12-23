using FluentValidation;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.FOSA.Entities;
using LS.Domain.Features.Banking.FOSA.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;

namespace LS.Application.Features.Banking.FOSA.Commands;

public record OverTheCounterTransactionCommand(
    Guid TellerTillId,
    Guid FosaAccountId,
    OtcTransactionType TransactionType,
    decimal Amount,
    string Reference) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal class OverTheCounterTransactionCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    ICurrentTenantProvider tenantProvider,
    IContextEventPublisher<IBankingUnitOfWork> publisher,
    IMemberDirectory members) : IRequestHandler<OverTheCounterTransactionCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(OverTheCounterTransactionCommand request, CancellationToken cancellationToken)
    {
        if (request.Amount <= 0 || decimal.Round(request.Amount, 2) != request.Amount
            || request.TransactionType is not (OtcTransactionType.CashDeposit or OtcTransactionType.CashWithdrawal)
            || string.IsNullOrWhiteSpace(request.Reference) || request.Reference.Length > 100)
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule("Provide a positive cash amount with at most two decimal places, a supported transaction type and a reference."));
        }

        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<bool>(AppError.Forbidden("A tenant is required."));
        }

        return await unitOfWork.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                var existing = await unitOfWork.FosaTransactionRepository.ListAsync(
                    q => q.Where(transaction => transaction.Reference == request.Reference && transaction.ReversedAt == null).Take(2), cancellationToken)
                    .ConfigureAwait(false);

                if (existing.Count != 0)
                {
                    var prior = existing[0];
                    return existing.Count == 1 && prior.FosaAccountId == request.FosaAccountId
                        && prior.TellerTillId == request.TellerTillId && prior.Type == request.TransactionType && prior.Amount == request.Amount
                        ? AppResponses.Success("Over the counter transaction already processed.", true)
                        : AppResponses.Conflict<bool>("The cash transaction reference is already in use.");
                }

                var till = await unitOfWork.TellerTillRepository.FindByIdAsync(request.TellerTillId, cancellationToken).ConfigureAwait(false);

                if (till is null || till.Status != TillStatus.Open)
                {
                    return AppResponses.Failure<bool>("Teller till is invalid or not open.");
                }

                if (till.AssignedTellerUserId is { } teller
                && !string.Equals(teller.ToString(), actorProvider.ActorId, StringComparison.OrdinalIgnoreCase))
                {
                    return AppResponses.Failure<bool>(AppError.BusinessRule("Only the teller who opened this till can use it."));
                }

                var account = await unitOfWork.FosaAccountRepository.FindByIdAsync(request.FosaAccountId, cancellationToken).ConfigureAwait(false);

                if (account is null || !account.IsActive)
                {
                    return AppResponses.Failure<bool>("FOSA account is invalid or inactive.");
                }

                if (request.TransactionType == OtcTransactionType.CashWithdrawal)
                {
                    if (account.Balance + account.OverdraftLimit < request.Amount)
                    {
                        return AppResponses.Failure<bool>("Insufficient funds in FOSA account.");
                    }

                    if (till.CurrentBalance < request.Amount)
                    {
                        return AppResponses.Failure<bool>("Teller till does not have enough cash for this withdrawal.");
                    }

                    account.Balance -= request.Amount;
                    till.CurrentBalance -= request.Amount;
                }
                else if (request.TransactionType == OtcTransactionType.CashDeposit)
                {
                    if (!await members.CanPayInAsync(account.MemberId, tenantId, cancellationToken).ConfigureAwait(false))
                    {
                        return AppResponses.Failure<bool>(BankingErrors.MemberCannotPayIn);
                    }

                    account.Balance += request.Amount;
                    till.CurrentBalance += request.Amount;

                    if (till.CurrentBalance > till.MaxLimit)
                    {
                        // We could block it, or just allow it and let the UI warn the teller to do a Vault Drop.
                        // For simplicity, we just allow the deposit but this is where an alert would trigger.
                    }
                }

                var transaction = FosaTransaction.Create(
                    request.FosaAccountId,
                    request.TellerTillId,
                    request.TransactionType,
                    request.Amount,
                    request.Reference,
                    actorProvider.ActorId
                );

                await unitOfWork.FosaTransactionRepository.CreateAsync(transaction, cancellationToken).ConfigureAwait(false);

                await unitOfWork.FosaAccountRepository.UpdateAsync(account, cancellationToken).ConfigureAwait(false);
                await unitOfWork.TellerTillRepository.UpdateAsync(till, cancellationToken).ConfigureAwait(false);

                await publisher.PublishAsync(FosaJournals.Cash(tenantId, transaction), cancellationToken).ConfigureAwait(false);

                return AppResponses.Success<bool>("Over the counter transaction processed successfully.", true);
            },
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess)
            .ConfigureAwait(false);
    }
}
