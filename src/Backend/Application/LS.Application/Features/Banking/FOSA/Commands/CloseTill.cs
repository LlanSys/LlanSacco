using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.FOSA.Entities;
using LS.Domain.Features.Banking.FOSA.Enums;
using LS.Domain.Features.Banking.FOSA.ValueObjects;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.FOSA.Commands;

/// <summary>Closes a till on its counted cash. The till then holds what was counted, and any difference goes to the ledger.</summary>
public record CloseTillCommand(Guid TellerTillId, DenominationBreakdown Breakdown, string Remarks) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal class CloseTillCommandHandler(
    IBankingUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    IContextEventPublisher<IBankingUnitOfWork> publisher) : IRequestHandler<CloseTillCommand, AppResponse<Guid>>
{
    public Task<AppResponse<Guid>> Handle(CloseTillCommand request, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            () => CloseAsync(request, cancellationToken),
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess);

    private async Task<AppResponse<Guid>> CloseAsync(CloseTillCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;

        if (tenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        if (request.Breakdown is not
            {
                Note1000Count: >= 0, Note500Count: >= 0, Note200Count: >= 0,
                Note100Count: >= 0, Note50Count: >= 0, Coin20Count: >= 0, Coin10Count: >= 0,
                Coin5Count: >= 0, Coin1Count: >= 0
            })
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("Provide non-negative denomination counts."));
        }

        var till = await unitOfWork.TellerTillRepository.FindByIdAsync(request.TellerTillId, cancellationToken).ConfigureAwait(false);

        if (till is null)
        {
            return AppResponses.NotFound<Guid>("Teller till not found.");
        }

        if (till.Status != TillStatus.Open)
        {
            return AppResponses.Failure<Guid>("Teller till is not open.");
        }

        var balancingRecord = new TillBalancingRecord
        {
            TellerTillId = till.Id,
            SystemBalance = till.CurrentBalance,
            PhysicalCount = request.Breakdown.TotalValue,
            Breakdown = request.Breakdown,
            Remarks = request.Remarks,
            CreatedBy = till.AssignedTellerUserId?.ToString() ?? "System"
        };

        await unitOfWork.TillBalancingRecordRepository.CreateAsync(balancingRecord, cancellationToken).ConfigureAwait(false);

        till.CurrentBalance = balancingRecord.PhysicalCount;
        till.Status = TillStatus.Closed;
        till.AssignedTellerUserId = null;
        till.OpenedAt = null;

        await unitOfWork.TellerTillRepository.UpdateAsync(till, cancellationToken).ConfigureAwait(false);

        if (balancingRecord.Variance == 0)
        {
            return AppResponses.Success<Guid>("Till closed successfully. Balances matched.", balancingRecord.Id);
        }

        await publisher.PublishAsync(FosaJournals.TillVariance(tenantId, till, balancingRecord), cancellationToken).ConfigureAwait(false);
        return AppResponses.Success<Guid>(FormattableString.Invariant($"Till closed. Cash was {Math.Abs(balancingRecord.Variance):N2} {(balancingRecord.Variance < 0 ? "short" : "over")}."), balancingRecord.Id);
    }
}
