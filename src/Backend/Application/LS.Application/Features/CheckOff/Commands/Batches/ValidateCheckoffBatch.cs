using FluentValidation;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.CheckOff.Services;
using LS.Application.Features.Membership.Contracts.Interfaces;

namespace LS.Application.Features.CheckOff.Commands.Batches;

public record ValidateCheckoffBatchCommand(Guid BatchId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

internal sealed class ValidateCheckoffBatchCommandHandler(
    ICheckOffUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IMemberDirectory members,
    CheckoffLineChecks lineChecks)
    : IRequestHandler<ValidateCheckoffBatchCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(ValidateCheckoffBatchCommand request, CancellationToken cancellationToken)
    {
        if (tenantProvider.TenantId == Guid.Empty)
        {
            return AppResponses.Failure<bool>(AppError.Forbidden("A tenant context is required."));
        }

        return await unitOfWork.ExecuteInTransactionAsync(
            async () =>
            {
                var batch = await unitOfWork.CheckoffBatchRepository.FirstOrDefaultAsync(
                    b => b.Id == request.BatchId && b.TenantId == tenantProvider.TenantId, cancellationToken);

                if (batch == null)
                {
                    return AppResponses.NotFound<bool>("Batch not found.");
                }

                // A failed batch can pass once its cause is fixed, for example a member added to the employer.
                if (batch.Status is not (CheckoffBatchStatus.Staged or CheckoffBatchStatus.Failed))
                {
                    return AppResponses.Conflict<bool>("Only a batch that is not validated yet can be validated.");
                }

                var rows = await unitOfWork.CheckoffStagingRowRepository.ListAsync(
                    q => q.Where(r => r.CheckoffBatchId == batch.Id && r.TenantId == tenantProvider.TenantId), cancellationToken);

                if (rows.Count == 0)
                {
                    return AppResponses.Failure<bool>("An empty batch cannot be validated.");
                }

                // Payroll identifiers are opaque, case-sensitive values. Never choose an arbitrary match.
                var payrollNumbers = rows.Select(r => r.RawPayrollNumber).Distinct(StringComparer.Ordinal).ToArray();
                var employments = new List<MemberEmployment>();

                foreach (var chunk in payrollNumbers.Chunk(500))
                {
                    employments.AddRange(await unitOfWork.MemberEmploymentRepository.ListAsync(
                        q => q.Where(e =>
                            e.TenantId == tenantProvider.TenantId && e.EmployerId == batch.EmployerId && e.IsActive &&
                            chunk.Contains(e.EmployeePayrollNumber)),
                        cancellationToken));
                }
                var matches = employments.DistinctBy(e => e.Id).ToLookup(e => e.EmployeePayrollNumber, StringComparer.Ordinal);
                var duplicates = rows.GroupBy(r => r.RawPayrollNumber, StringComparer.Ordinal)
                    .Where(g => g.Skip(1).Any())
                    .Select(g => g.Key)
                    .ToHashSet(StringComparer.Ordinal);

                var canPayIn = await members.GetMembersWhoCanPayInAsync(
                    employments.Select(e => e.MemberId).Distinct().ToArray(), tenantProvider.TenantId, cancellationToken);

                var checks = await lineChecks
                    .PrepareAsync(tenantProvider.TenantId, rows, [.. matches.Where(g => g.Count() == 1).Select(g => g.Single())], cancellationToken)
                    .ConfigureAwait(false);

                var balanced = rows.Sum(r => r.TotalDeducted) == batch.TotalAmountReceived;
                var invalidCount = 0;

                foreach (var row in rows)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    row.ResolvedMemberId = null;
                    row.ExceptionReason = null;
                    var candidates = matches[row.RawPayrollNumber].ToArray();

                    if (!balanced)
                    {
                        row.ExceptionReason = "Batch total does not match the staged deductions.";
                    }
                    else if (duplicates.Contains(row.RawPayrollNumber))
                    {
                        row.ExceptionReason = "Duplicate payroll number in this batch.";
                    }
                    else if (candidates.Length == 1 && checks.FindSplitProblem(row) is { } splitProblem)
                    {
                        row.ExceptionReason = splitProblem;
                    }
                    else if (candidates.Length > 0 && !HasValidAmounts(row))
                    {
                        row.ExceptionReason = "Deduction amounts are invalid or do not balance.";
                    }
                    else if (candidates.Length == 0)
                    {
                        row.ExceptionReason = "Employee payroll number not found for this employer.";
                    }
                    else if (candidates.Length != 1)
                    {
                        row.ExceptionReason = "Multiple active employments match this payroll number.";
                    }
                    else if (row.AmountForSavings + row.AmountForShares > 0 && !canPayIn.Contains(candidates[0].MemberId))
                    {
                        row.ExceptionReason = "This member has not been approved, or is no longer a member.";
                    }
                    else if (checks.FindProblem(row, candidates[0].MemberId) is { } problem)
                    {
                        row.ExceptionReason = problem;
                    }
                    else
                    {
                        row.ResolvedMemberId = candidates[0].MemberId;
                    }

                    row.Status = row.ExceptionReason is null ? CheckoffRowStatus.Validated : CheckoffRowStatus.Exception;

                    if (row.ExceptionReason is not null)
                    {
                        invalidCount++;
                    }
                }
                batch.ValidatedBy = actorProvider.ActorId;
                batch.Status = invalidCount == 0 ? CheckoffBatchStatus.Validated : CheckoffBatchStatus.Failed;
                await unitOfWork.CheckoffStagingRowRepository.UpdateRangeAsync(new Collection<CheckoffStagingRow>(rows), cancellationToken);
                await unitOfWork.CheckoffBatchRepository.UpdateAsync(batch, cancellationToken);
                // Validation itself succeeded; Data reports validity and the persisted row diagnostics explain failures.
                return AppResponses.Success($"Batch validation completed. {invalidCount} invalid rows.", invalidCount == 0);
            },
            cancellationToken);
    }

    private static bool HasValidAmounts(CheckoffStagingRow row) =>
        row.AmountForSavings >= 0 && row.AmountForShares >= 0 && row.AmountForLoans >= 0
        && row.TotalDeducted > 0 && row.TotalDeducted == row.AmountForSavings + row.AmountForShares + row.AmountForLoans;
}
