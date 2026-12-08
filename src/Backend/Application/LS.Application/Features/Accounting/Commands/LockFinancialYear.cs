using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Services;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Commands;

/// <summary>Stops anything being posted in a finished year or before it.</summary>
public sealed record LockFinancialYearCommand(FinancialYearLockRequest Request) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class LockFinancialYearCommandHandler(
    IAccountingUnitOfWork unitOfWork,
    LedgerLocks locks,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider) : IRequestHandler<LockFinancialYearCommand, AppResponse<bool>>
{
    public Task<AppResponse<bool>> Handle(LockFinancialYearCommand command, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteInTransactionAsync(() => LockAsync(command.Request, cancellationToken), cancellationToken);

    private async Task<AppResponse<bool>> LockAsync(FinancialYearLockRequest request, CancellationToken cancellationToken)
    {
        await unitOfWork.LedgerLockRepository.HoldForChangeAsync(cancellationToken).ConfigureAwait(false);
        var open = await locks.GetOpenYearsAsync(cancellationToken).ConfigureAwait(false);

        if (!open.Any(y => y.Year == request.Year))
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule($"{request.Year} is already locked or has not ended."));
        }

        var year = open.Single(y => y.Year == request.Year);
        var problems = await locks.FindProblemsAsync(year, cancellationToken).ConfigureAwait(false);

        if (problems.FirstOrDefault(p => p.Blocks) is { } problem)
        {
            return AppResponses.Failure<bool>(AppError.BusinessRule(problem.Message));
        }

        await unitOfWork.LedgerLockRepository.CreateAsync(
            new LedgerLock
            {
                TenantId = tenantProvider.TenantId,
                Year = year.Year,
                LockedThrough = year.End,
                Reason = request.Reason?.Trim(),
                CreatedBy = actorProvider.ActorId
            },
            cancellationToken)
            .ConfigureAwait(false);

        return AppResponses.Success("Year locked.", true);
    }
}
