using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.CheckOff.Dtos;
using MediatR;

namespace LS.Application.Features.CheckOff.Commands.Batches;

public sealed record UploadCheckoffBatchCommand(UploadCheckoffBatchRequest Request) : IRequest<AppResponse<Guid>>, INoCacheInvalidation;

internal sealed class UploadCheckoffBatchCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IWriteConflicts writeConflicts) : IRequestHandler<UploadCheckoffBatchCommand, AppResponse<Guid>>
{
    public async Task<AppResponse<Guid>> Handle(UploadCheckoffBatchCommand command, CancellationToken cancellationToken)
    {
        if (tenantProvider.TenantId == Guid.Empty)
        {
            return AppResponses.Failure<Guid>(AppError.Forbidden("A tenant is required."));
        }

        try
        {
            return await unitOfWork
                .ExecuteInTransactionAsync(() => UploadAsync(command.Request, tenantProvider.TenantId, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (writeConflicts.IsConflict(exception))
        {
            return AppResponses.Conflict<Guid>("This batch was just uploaded or changed by someone else. Refresh and try again.");
        }
    }

    private async Task<AppResponse<Guid>> UploadAsync(UploadCheckoffBatchRequest request, Guid tenantId, CancellationToken cancellationToken)
    {
        var employer = await unitOfWork.EmployerRepository
            .FirstOrDefaultAsync(e => e.TenantId == tenantId && e.Id == request.EmployerId, cancellationToken)
            .ConfigureAwait(false);

        if (employer is null)
        {
            return AppResponses.NotFound<Guid>("Employer not found.");
        }

        if (!employer.IsActive)
        {
            return AppResponses.Failure<Guid>(AppError.BusinessRule("This employer is inactive."));
        }

        var reference = request.BatchReference.Trim();

        if (await unitOfWork.CheckoffBatchRepository
            .AnyAsync(
                b => b.TenantId == tenantId && b.EmployerId == employer.Id && b.BatchReference == reference
                    && b.Status != CheckoffBatchStatus.Cancelled && b.Id != request.ReplacesBatchId,
                cancellationToken)
            .ConfigureAwait(false))
        {
            return AppResponses.Conflict<Guid>($"{employer.Name} already has a batch with reference {reference}.");
        }

        if (request.ReplacesBatchId is { } replacedId)
        {
            var replaced = await unitOfWork.CheckoffBatchRepository
                .FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Id == replacedId && b.EmployerId == employer.Id, cancellationToken)
                .ConfigureAwait(false);

            if (replaced is null)
            {
                return AppResponses.NotFound<Guid>("The batch to replace was not found for this employer.");
            }

            if (!replaced.CanBeCancelled)
            {
                return AppResponses.Conflict<Guid>("This batch can no longer be replaced.");
            }

            // Saved first, so the new batch can take its reference.
            replaced.Status = CheckoffBatchStatus.Cancelled;
            await unitOfWork.CheckoffBatchRepository.UpdateAsync(replaced, cancellationToken).ConfigureAwait(false);
            await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }

        var actor = actorProvider.ActorId;
        var period = new DateTime(request.ProcessingPeriod.Year, request.ProcessingPeriod.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var batch = CheckoffBatch.Create(tenantId, employer.Id, reference, period, request.Rows.Sum(row => row.Total), actor);
        await unitOfWork.CheckoffBatchRepository.CreateAsync(batch, cancellationToken).ConfigureAwait(false);

        foreach (var line in request.Rows)
        {
            var loans = line.Loans ?? [];
            var row = CheckoffStagingRow.Create(
                tenantId, batch.Id, line.PayrollNumber.Trim(), line.MemberName.Trim(), line.Savings, line.Shares, loans.Sum(loan => loan.Amount), actor);

            row.TotalDeducted = line.Total;
            row.IsTotalOnly = !line.HasSplit;
            await unitOfWork.CheckoffStagingRowRepository.CreateAsync(row, cancellationToken).ConfigureAwait(false);

            foreach (var loan in loans)
            {
                await unitOfWork.CheckoffStagingLoanAllocationRepository
                    .CreateAsync(
                        CheckoffStagingLoanAllocation.Create(tenantId, row.Id, null, loan.Amount, actor, loan.LoanNumber.Trim()),
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        return AppResponses.Success("Batch uploaded. Validate it next.", batch.Id);
    }
}
