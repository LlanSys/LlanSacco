using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.Banking.Contracts;
using LS.SharedKernel.Dtos.Banking.FOSA;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.Banking.FOSA.Queries;

public sealed record GetTellerDeskQuery : IRequest<AppResponse<TellerDeskResponse>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "Cash balances must be current.";
}

internal sealed class GetTellerDeskQueryHandler(IBankingUnitOfWork unitOfWork)
    : IRequestHandler<GetTellerDeskQuery, AppResponse<TellerDeskResponse>>
{
    public async Task<AppResponse<TellerDeskResponse>> Handle(GetTellerDeskQuery query, CancellationToken cancellationToken)
    {
        var tills = await unitOfWork.TellerTillRepository.ListAsync(q => q.OrderBy(t => t.TillName), cancellationToken).ConfigureAwait(false);
        var vaults = await unitOfWork.VaultRepository.ListAsync(q => q.OrderBy(v => v.Name), cancellationToken).ConfigureAwait(false);

        return AppResponses.Success(new TellerDeskResponse(
            tills.ConvertAll(t => new TillResponse(t.Id, t.TillName, t.CurrentBalance, t.MaxLimit, t.Status.ToString(), t.AssignedTellerUserId)),
            vaults.ConvertAll(v => new VaultResponse(v.Id, v.Name, v.CurrentBalance))));
    }
}
