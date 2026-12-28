using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.CheckOff.Dtos;
using MediatR;

namespace LS.Application.Features.CheckOff.Queries.Reversals;

/// <summary>The lines of a reversal request, for whoever asked for it and for approvers.</summary>
public sealed record GetCheckoffReversalLinesQuery(Guid ReversalId) : IRequest<AppResponse<List<CheckoffReversalLineResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Lines change one by one while a reversal is carried out.";
}

internal sealed class GetCheckoffReversalLinesQueryHandler(
    ICheckOffUnitOfWork unitOfWork,
    IMemberDirectory members,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IActorPermissions permissions)
    : IRequestHandler<GetCheckoffReversalLinesQuery, AppResponse<List<CheckoffReversalLineResponse>>>
{
    public async Task<AppResponse<List<CheckoffReversalLineResponse>>> Handle(
        GetCheckoffReversalLinesQuery query, CancellationToken cancellationToken)
    {
        var tenantId = tenantProvider.TenantId;
        var actor = actorProvider.ActorId;
        var reversal = await unitOfWork.CheckoffReversalRepository
            .FirstOrDefaultAsync(r => r.TenantId == tenantId && r.Id == query.ReversalId, cancellationToken)
            .ConfigureAwait(false);

        if (reversal?.CheckoffBatchId is not { } batchId
            || (!reversal.IsRequestedBy(actor)
                && !await permissions.HasPermissionAsync(actor, CheckoffReversalRules.ApprovePermission, cancellationToken).ConfigureAwait(false)))
        {
            return AppResponses.NotFound<List<CheckoffReversalLineResponse>>("Reversal request not found.");
        }

        var lines = await unitOfWork.CheckoffReversalLineRepository
            .ListAsync(q => q.Where(l => l.CheckoffReversalId == reversal.Id), cancellationToken)
            .ConfigureAwait(false);

        var rows = (await unitOfWork.CheckoffStagingRowRepository
            .ListAsync(
                q => q.Where(r => r.TenantId == tenantId && r.CheckoffBatchId == batchId && r.PostedAmount != 0)
                    .Select(r => new { r.Id, r.RawPayrollNumber, r.RawMemberName, r.ResolvedMemberId }),
                cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(row => row.Id);

        var names = await members
            .GetDisplayNamesAsync(
                [.. lines.Select(line => rows[line.CheckoffStagingRowId].ResolvedMemberId).OfType<Guid>().Distinct()], cancellationToken)
            .ConfigureAwait(false);

        return AppResponses.Success(lines
            .Select(line => (Line: line, Row: rows[line.CheckoffStagingRowId]))
            .OrderBy(pair => pair.Row.RawPayrollNumber, StringComparer.Ordinal)
            .Select(pair => new CheckoffReversalLineResponse(
                pair.Line.Id,
                pair.Row.RawPayrollNumber,
                names.GetValueOrDefault(pair.Row.ResolvedMemberId ?? Guid.Empty, pair.Row.RawMemberName),
                pair.Line.Amount,
                pair.Line.ReversedAmount,
                pair.Line.Status.ToString(),
                pair.Line.Problem))
            .ToList());
    }
}
