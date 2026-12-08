using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Services;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Commands;

/// <summary>Reopens the newest locked year. Earlier years stay locked.</summary>
public sealed record ReopenFinancialYearCommand(FinancialYearLockRequest Request) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class ReopenFinancialYearCommandHandler(
    IAccountingUnitOfWork unitOfWork,
    LedgerLocks locks,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider) : IRequestHandler<ReopenFinancialYearCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(ReopenFinancialYearCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(() => ReopenAsync(command.Request, cancellationToken), cancellationToken);

    private async Task<AppResponse<bool>> ReopenAsync(FinancialYearLockRequest request, CancellationToken cancellationToken)
    {
        await unitOfWork.LedgerLockRepository.HoldForChangeAsync(cancellationToken).ConfigureAwait(false);

        if (await locks.GetNewestLockedYearAsync(cancellationToken).ConfigureAwait(false) is not { } year || year.Year != request.Year)
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule("Only the most recent locked year can be reopened."));
        }

        await unitOfWork.LedgerLockRepository.CreateAsync(
            new LedgerLock
            {
                TenantId = tenantProvider.TenantId,
                Year = year.Year,
                IsReopening = true,
                LockedThrough = year.Start.AddDays(-1),
                Reason = request.Reason?.Trim(),
                CreatedBy = actorProvider.ActorId
            },
            cancellationToken)
            .ConfigureAwait(false);

        return AppResponses.Success("Year reopened.", true);
    }
}
