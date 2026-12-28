using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.CheckOff.Services;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.CheckOff.Dtos;
using MediatR;

namespace LS.Application.Features.CheckOff.Queries.Reversals;

/// <summary>The posted lines of a batch, and why some cannot be reversed. Shown before a reversal is asked for.</summary>
public sealed record GetReversibleCheckoffLinesQuery(Guid BatchId) : IRequest<AppResponse<List<CheckoffReversibleLineResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Members spend and repay all the time, which decides what can be reversed.";
}

internal sealed class GetReversibleCheckoffLinesQueryHandler(
    ICheckOffUnitOfWork unitOfWork,
    CheckoffReversalChecks checks,
    ICurrentTenantProvider tenantProvider)
    : IRequestHandler<GetReversibleCheckoffLinesQuery, AppResponse<List<CheckoffReversibleLineResponse>>>
{
    public async Task<AppResponse<List<CheckoffReversibleLineResponse>>> Handle(
        GetReversibleCheckoffLinesQuery query, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var rows = await unitOfWork.CheckoffStagingRowRepository
            .ListAsync(
                q => q.Where(r => r.TenantId == tenantId && r.CheckoffBatchId == query.BatchId && r.PostedAmount != 0)
                    .OrderBy(r => r.RawPayrollNumber)
                    .ThenBy(r => r.Id),
                cancellationToken)
            .ConfigureAwait(false);

        var problems = await checks.FindProblemsAsync(rows, cancellationToken).ConfigureAwait(false);
        return AppResponses.Success(rows.ConvertAll(row => new CheckoffReversibleLineResponse(
            row.Id, row.PostedAmount - row.ReversedAmount, problems[row.Id])));
    }
}
