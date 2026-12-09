using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Dividends.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Banking.Dividends.Dtos;
using MediatR;

namespace LS.Application.Features.Banking.Dividends.Commands;

/// <summary>Moves the required part of a locked year's surplus to the statutory reserve.</summary>
public sealed record RecordReserveTransferCommand(RecordReserveTransferRequest Request) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class RecordReserveTransferCommandHandler(
    IBankingUnitOfWork unitOfWork,
    IContextEventPublisher<IBankingUnitOfWork> publisher,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    ILedgerLocks ledgerLocks,
    DividendRules dividendRules,
    TimeProvider timeProvider) : IRequestHandler<RecordReserveTransferCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(RecordReserveTransferCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<bool>(AppError.Forbidden("A tenant is required."));
        }

        var settings = await unitOfWork.BankingSettingsRepository.GetOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var year = new FinancialYear(command.Request.Year, settings.FinancialYearEndMonth);

        // Until the year is locked its surplus can still change.
        if (await ledgerLocks.GetLockedThroughAsync(cancellationToken).ConfigureAwait(false) is not { } lockedThrough || lockedThrough < year.End)
        {
            return AppResponses.Failure<bool>(
                AppError.BusinessRule($"Lock the {year.Year} financial year before moving its surplus to the reserve."));
        }

        var requirements = await dividendRules.GetAsync(year, settings, 0, cancellationToken).ConfigureAwait(false);
        var amount = requirements.ReserveRequired - requirements.ReserveRecorded;

        if (amount <= 0)
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule(requirements.ReserveRequired > 0
                ? $"The {year.Year} reserve transfer is already recorded."
                : $"There is nothing to move to the reserve for {year.Year}."));
        }

        var transfer = new ReserveTransfer
        {
            TenantId = tenantId,
            Year = year.Year,
            Number = 1 + await unitOfWork.ReserveTransferRepository
                .CountAsync(t => t.TenantId == tenantId && t.Year == year.Year, cancellationToken)
                .ConfigureAwait(false),
            Amount = amount,
            CreatedBy = actorProvider.ActorId
        };

        await unitOfWork.ReserveTransferRepository.CreateAsync(transfer, cancellationToken).ConfigureAwait(false);
        await publisher.PublishAsync(DividendJournals.Reserved(transfer, timeProvider.GetUtcNow()), cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        return AppResponses.Success("Reserve transfer recorded.", true);
    }
}
