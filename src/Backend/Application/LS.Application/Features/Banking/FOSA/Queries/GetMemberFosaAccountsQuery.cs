using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.SharedKernel.Dtos.Banking.FOSA;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.FOSA.Queries;

public sealed record GetMemberFosaAccountsQuery(Guid MemberId) : IRequest<AppResponse<List<FosaAccountResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "FOSA balances must be current.";
}

internal sealed class GetMemberFosaAccountsQueryHandler(IBankingUnitOfWork unitOfWork)
    : IRequestHandler<GetMemberFosaAccountsQuery, AppResponse<List<FosaAccountResponse>>>
{
    public async Task<AppResponse<List<FosaAccountResponse>>> Handle(GetMemberFosaAccountsQuery query, CancellationToken cancellationToken) =>
        AppResponses.Success(await unitOfWork.FosaAccountRepository.ListAsync(
            q => q.Where(a => a.MemberId == query.MemberId)
                .Select(a => new FosaAccountResponse(a.Id, a.AccountNumber, a.Balance, a.IsActive)),
            cancellationToken)
            .ConfigureAwait(false));
}
