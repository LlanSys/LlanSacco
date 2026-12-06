using LS.Application.Features.IAM.ExternalSignIn.Queries;
using LS.Domain.Features.IAM.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.ExternalSignIn.Dtos;
using MediatR;

namespace LS.Infrastructure.Features.IAM.ExternalSignIn.QueryHandlers;

internal sealed class GetSignInBindings(IIamUnitOfWork unitOfWork, TimeProvider clock)
    : IRequestHandler<GetSignInBindingsQuery, AppResponse<SignInBindingsResponse>>
{
    public async Task<AppResponse<SignInBindingsResponse>> Handle(GetSignInBindingsQuery request, CancellationToken cancellationToken)
    {
        return AppResponses.Success(await SignInBindingListing.ReadAsync(unitOfWork, clock.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false));
    }
}
