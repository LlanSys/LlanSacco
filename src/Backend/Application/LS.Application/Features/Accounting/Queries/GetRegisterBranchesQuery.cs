using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Branches.Dtos;
using MediatR;

namespace LS.Application.Features.Accounting.Queries;

/// <summary>Every branch, closed ones included, to filter posted journals by.</summary>
public sealed record GetRegisterBranchesQuery : IRequest<AppResponse<IReadOnlyList<BranchResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "A branch added or closed just now must show.";
}

internal sealed class GetRegisterBranchesQueryHandler(IBranchDirectory branches)
    : IRequestHandler<GetRegisterBranchesQuery, AppResponse<IReadOnlyList<BranchResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<BranchResponse>>> Handle(
        GetRegisterBranchesQuery request, CancellationToken cancellationToken)
    {
        var all = await branches.ListAllAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<BranchResponse> responses =
            [.. all.Select(branch => new BranchResponse(branch.Id, branch.Code, branch.Name, branch.IsHeadOffice, branch.IsActive))];

        return AppResponses.Success(responses);
    }
}
