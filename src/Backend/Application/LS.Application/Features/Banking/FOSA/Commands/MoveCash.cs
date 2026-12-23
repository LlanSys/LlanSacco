using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.FOSA.Entities;
using LS.Domain.Features.Banking.FOSA.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Banking.FOSA;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.FOSA.Commands;

/// <summary>Moves cash between the bank and a vault, or gives an open till cash from a vault.</summary>
public sealed record MoveCashCommand(MoveCashRequest Request) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class MoveCashCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IContextEventPublisher<IBankingUnitOfWork> publisher) : IRequestHandler<MoveCashCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(MoveCashCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => MoveAsync(command.Request, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<bool>> MoveAsync(MoveCashRequest request, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<bool>(AppError.Forbidden("A tenant is required."));
        }

        if (!Enum.TryParse<CashMovementType>(request.Type, true, out var type)
            || type is not (CashMovementType.OpeningCash or CashMovementType.BankToVault or CashMovementType.VaultToBank or CashMovementType.VaultToTill)
            || request.Amount <= 0)
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule("Choose a kind of movement and a positive amount."));
        }

        var prior = await unitOfWork.CashMovementRepository
            .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.Id == request.RequestId, cancellationToken)
            .ConfigureAwait(false);

        if (prior is not null)
        {
            return prior.Type == type && prior.VaultId == request.VaultId && prior.Amount == request.Amount
                && prior.TellerTillId == (type == CashMovementType.VaultToTill ? request.TellerTillId : null)
                ? AppResponses.Success("Cash already moved.", true)
                : AppResponses.Conflict<bool>("This request was already used for a different movement.");
        }

        var vault = await unitOfWork.VaultRepository.FindByIdAsync(request.VaultId, cancellationToken).ConfigureAwait(false);

        if (vault is null)
        {
            return AppResponses.NotFound<bool>("Vault not found.");
        }

        if (type is CashMovementType.VaultToBank or CashMovementType.VaultToTill && vault.CurrentBalance < request.Amount)
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule("The vault does not hold that much cash."));
        }

        if (type == CashMovementType.OpeningCash && await HasHistoryAsync(vault, cancellationToken).ConfigureAwait(false))
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule("Opening cash can be entered only before a vault is first used."));
        }

        TellerTill? till = null;

        if (type == CashMovementType.VaultToTill)
        {
            till = await unitOfWork.TellerTillRepository.FindByIdAsync(request.TellerTillId ?? Guid.Empty, cancellationToken)
                .ConfigureAwait(false);

            if (till is null || till.Status != TillStatus.Open)
            {
                return AppResponses.Failure<bool>(AppError.BusinessRule("Choose an open till."));
            }

            if (till.MaxLimit > 0 && till.CurrentBalance + request.Amount > till.MaxLimit)
            {
                return AppResponses.Failure<bool>(AppError.BusinessRule($"The till may hold at most {till.MaxLimit:N2}."));
            }

            till.CurrentBalance += request.Amount;
            await unitOfWork.TellerTillRepository.UpdateAsync(till, cancellationToken).ConfigureAwait(false);
        }

        vault.CurrentBalance += type is CashMovementType.VaultToBank or CashMovementType.VaultToTill ? -request.Amount : request.Amount;
        await unitOfWork.VaultRepository.UpdateAsync(vault, cancellationToken).ConfigureAwait(false);

        var movement = new CashMovement
        {
            Id = request.RequestId,
            TenantId = tenantId,
            Type = type,
            VaultId = vault.Id,
            TellerTillId = till?.Id,
            Amount = request.Amount,
            Reference = request.Reference.Trim(),
            CreatedBy = actorProvider.ActorId
        };

        await unitOfWork.CashMovementRepository.CreateAsync(movement, cancellationToken).ConfigureAwait(false);

        if (type is CashMovementType.BankToVault or CashMovementType.VaultToBank)
        {
            await publisher.PublishAsync(FosaJournals.Bank(tenantId, movement), cancellationToken).ConfigureAwait(false);
        }

        return AppResponses.Success("Cash moved.", true);
    }

    private async Task<bool> HasHistoryAsync(Vault vault, CancellationToken cancellationToken) =>
        vault.CurrentBalance != 0
        || await unitOfWork.CashMovementRepository.AnyAsync(m => m.VaultId == vault.Id, cancellationToken).ConfigureAwait(false)
        || await unitOfWork.VaultTransferRepository.AnyAsync(t => t.VaultId == vault.Id, cancellationToken).ConfigureAwait(false);
}
