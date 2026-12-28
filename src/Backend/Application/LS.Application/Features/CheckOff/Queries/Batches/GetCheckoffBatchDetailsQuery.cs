using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Enums;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.CheckOff.Dtos;
using MediatR;

namespace LS.Application.Features.CheckOff.Queries.Batches;

public record GetCheckoffBatchDetailsQuery(Guid BatchId) : IRequest<AppResponse<CheckoffBatchDetailsResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Batch details include row errors and results updated by validation and posting.";
}

internal sealed class GetCheckoffBatchDetailsQueryHandler(
    ICheckOffUnitOfWork unitOfWork,
    IMemberDirectory members,
    TimeProvider clock)
    : IRequestHandler<GetCheckoffBatchDetailsQuery, AppResponse<CheckoffBatchDetailsResponse>>
{
    public async Task<AppResponse<CheckoffBatchDetailsResponse>> Handle(GetCheckoffBatchDetailsQuery request, CancellationToken cancellationToken)
    {
        var batch = await unitOfWork.CheckoffBatchRepository.FirstOrDefaultAsync(
            b => b.Id == request.BatchId, cancellationToken);

        if (batch == null)
        {
            return AppResponses.NotFound<CheckoffBatchDetailsResponse>("Batch not found.");
        }

        var employer = await unitOfWork.EmployerRepository.FirstOrDefaultAsync(
            e => e.Id == batch.EmployerId, cancellationToken);

        var rows = await unitOfWork.CheckoffStagingRowRepository.ListAsync(
            q => q.Where(r => r.CheckoffBatchId == batch.Id).OrderBy(r => r.RawPayrollNumber).ThenBy(r => r.Id), cancellationToken);

        var rowIds = rows.Select(r => r.Id).ToList();

        var allocations = (await unitOfWork.CheckoffStagingLoanAllocationRepository.ListAsync(
            q => q.Where(a => rowIds.Contains(a.CheckoffStagingRowId) && a.Amount != 0), cancellationToken))
            .ToLookup(a => a.CheckoffStagingRowId);

        // The file may leave names out, so a matched line then shows the member it was matched to.
        var names = await members.GetDisplayNamesAsync(
            [.. rows.Where(r => string.IsNullOrWhiteSpace(r.RawMemberName)).Select(r => r.ResolvedMemberId).OfType<Guid>().Distinct()],
            cancellationToken);

        // The latest request of each line. One that was rejected or withdrawn says nothing about the line.
        var reversals = (await unitOfWork.CheckoffReversalLineRepository.ListAsync(
            q => q.Where(l => l.Reversal.CheckoffBatchId == batch.Id && l.Status != CheckoffReversalLineStatus.Dropped)
                .OrderBy(l => l.CreatedAt)
                .Select(l => new { l.CheckoffStagingRowId, l.Status, RequestStatus = l.Reversal.Status, l.Problem }),
            cancellationToken))
            .GroupBy(l => l.CheckoffStagingRowId)
            .ToDictionary(group => group.Key, group => group.Last());

        var rowResponses = rows.Select(r => new CheckoffStagingRowResponse(
            r.Id,
            r.RawPayrollNumber,
            string.IsNullOrWhiteSpace(r.RawMemberName) ? names.GetValueOrDefault(r.ResolvedMemberId ?? Guid.Empty, string.Empty) : r.RawMemberName,
            r.TotalDeducted,
            r.AmountForSavings,
            r.AmountForShares,
            r.AmountForLoans,
            r.PostedAmount,
            r.ReversedAmount,
            r.ResolvedMemberId,
            r.Status.ToString(),
            r.ExceptionReason,
            reversals.GetValueOrDefault(r.Id) is not { } reversal ? null
                : reversal is { Status: CheckoffReversalLineStatus.Requested, RequestStatus: CheckoffReversalStatus.Reversing }
                    ? nameof(CheckoffReversalStatus.Reversing)
                : reversal.Status.ToString(),
            reversals.GetValueOrDefault(r.Id)?.Problem,
            allocations[r.Id]
                .Select(a => new CheckoffStagingLoanAllocationResponse(a.Id, a.LoanId, a.LoanNumber, a.Amount))
                .ToList()
        ))
            .ToList();

        var response = new CheckoffBatchDetailsResponse(
            new CheckoffBatchResponse(
                batch.Id,
                batch.EmployerId,
                employer?.Name ?? "Unknown",
                batch.BatchReference,
                batch.ProcessingPeriod,
                batch.TotalAmountReceived,
                batch.Status.ToString(),
                batch.CreatedAt
            ),
            rowResponses,
            CheckoffPostingRules.CanRetry(
                batch,
                rows.Any(r => r.Status == CheckoffRowStatus.Validated && r.ExceptionReason is not null),
                clock.GetUtcNow())
        );

        return new AppResponse<CheckoffBatchDetailsResponse>(response, "Batch details retrieved successfully.");
    }
}
