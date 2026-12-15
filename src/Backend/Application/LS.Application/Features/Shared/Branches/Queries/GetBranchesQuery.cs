using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Shared.Branches.Mappings;
using LS.Domain.Features.Shared.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Branches.Dtos;
using MediatR;

namespace LS.Application.Features.Shared.Branches.Queries;

public sealed record GetBranchesQuery(bool IncludeInactive) : IRequest<AppResponse<IReadOnlyList<BranchResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Branch status decides which branches journal lines may use, so it is read fresh.";
}

internal sealed class GetBranchesQueryHandler(ISharedUnitOfWork unitOfWork)
    : IRequestHandler<GetBranchesQuery, AppResponse<IReadOnlyList<BranchResponse>>>
{
    public async Task<AppResponse<IReadOnlyList<BranchResponse>>> Handle(GetBranchesQuery request, CancellationToken cancellationToken)
    {
        var branches = await unitOfWork.BranchRepository
            .ListAsync(
                query => query
                    .Where(branch => request.IncludeInactive || branch.IsActive)
                    .OrderByDescending(branch => branch.IsHeadOffice)
                    .ThenBy(branch => branch.Name),
                cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<BranchResponse> responses = [.. branches.Select(branch => branch.ToResponse())];
        return AppResponses.Success(responses);
    }
}
