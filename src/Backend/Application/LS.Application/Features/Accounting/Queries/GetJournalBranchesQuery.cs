using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Branches.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Queries;

/// <summary>The active branches a journal line can be booked to, for whoever enters journals.</summary>
public sealed record GetJournalBranchesQuery : IRequest<AppResponse<IReadOnlyList<BranchResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Only active branches may be used, so the list is read fresh.";
}

internal sealed class GetJournalBranchesQueryHandler(IBranchDirectory branches)
    : IRequestHandler<GetJournalBranchesQuery, AppResponse<IReadOnlyList<BranchResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<BranchResponse>>> Handle(
        GetJournalBranchesQuery request, CancellationToken cancellationToken)
    {
        var active = await branches.ListActiveAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<BranchResponse> responses =
            [.. active.Select(branch => new BranchResponse(branch.Id, branch.Code, branch.Name, branch.IsHeadOffice, branch.IsActive))];

        return AppResponses.Success(responses);
    }
}
