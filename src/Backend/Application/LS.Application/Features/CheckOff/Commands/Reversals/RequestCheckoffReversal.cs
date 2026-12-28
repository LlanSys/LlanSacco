using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.CheckOff.Services;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.CheckOff.Dtos;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Reversals;

/// <summary>Asks for posted lines of a batch to be reversed. Nothing changes until someone else approves it.</summary>
public sealed record RequestCheckoffReversalCommand(Guid BatchId, CheckoffReversalRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class RequestCheckoffReversalCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    CheckoffReversalChecks checks,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts) : IRequestHandler<RequestCheckoffReversalCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(RequestCheckoffReversalCommand command, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var batch = await unitOfWork.CheckoffBatchRepository
            .FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Id == command.BatchId, cancellationToken)
            .ConfigureAwait(false);

        if (batch is null)
        {
            return AppResponses.NotFound<Guid>("Batch not found.");
        }

        var wanted = command.Request.RowIds.ToHashSet();
        var rows = (await unitOfWork.CheckoffStagingRowRepository
            .ListAsync(q => q.Where(r => r.TenantId == tenantId && r.CheckoffBatchId == batch.Id && r.PostedAmount != 0), cancellationToken)
            .ConfigureAwait(false))
            .FindAll(row => wanted.Contains(row.Id));

        if (rows.Count != wanted.Count)
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("Choose lines of this batch that were posted."));
        }

        var problems = await checks.FindProblemsAsync(rows, cancellationToken).ConfigureAwait(false);

        if (rows.Find(row => problems[row.Id] is not null) is { } refused)
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule($"Payroll number {refused.RawPayrollNumber}: {problems[refused.Id]}"));
        }

        var actor = actorProvider.ActorId;
        var reversal = new CheckoffReversal
        {
            TenantId = tenantId,
            EmployerId = batch.EmployerId,
            CheckoffBatchId = batch.Id,
            Amount = rows.Sum(row => row.PostedAmount),
            Reason = command.Request.Reason.Trim(),
            CreatedBy = actor
        };

        try
        {
            await unitOfWork.CheckoffReversalRepository.CreateAsync(reversal, cancellationToken).ConfigureAwait(false);

            foreach (var row in rows)
            {
                await unitOfWork.CheckoffReversalLineRepository.CreateAsync(
                    new CheckoffReversalLine
                    {
                        TenantId = tenantId,
                        CheckoffReversalId = reversal.Id,
                        CheckoffStagingRowId = row.Id,
                        Amount = row.PostedAmount,
                        CreatedBy = actor
                    },
                    cancellationToken)
                    .ConfigureAwait(false);
            }

            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<Guid>(CheckoffReversalChecks.AlreadyRequested);
        }

        return AppResponses.Success("Reversal requested. Someone else must approve it.", reversal.Id);
    }
}
