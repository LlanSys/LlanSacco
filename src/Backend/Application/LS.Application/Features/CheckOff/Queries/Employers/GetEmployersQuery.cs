using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.CheckOff.Dtos;
using MediatR;

namespace LS.Application.Features.CheckOff.Queries.Employers;

public sealed record GetEmployersQuery : IRequest<AppResponse<List<EmployerResponse>>>, IUncachedQuery
{
    string IUncachedQuery.CacheBypassReason => "CheckOff operators see employer registration and linkage changes immediately.";
}

internal sealed class GetEmployersQueryHandler(ICheckOffUnitOfWork unitOfWork, ICurrentTenantProvider tenantProvider)
    : IRequestHandler<GetEmployersQuery, AppResponse<List<EmployerResponse>>>
{
    public async Task<AppResponse<List<EmployerResponse>>> Handle(GetEmployersQuery request, CancellationToken cancellationToken) =>
        AppResponses.Success(await EmployerMapping.ReadAsync(unitOfWork, tenantProvider.TenantId, null, cancellationToken).ConfigureAwait(false));
}
