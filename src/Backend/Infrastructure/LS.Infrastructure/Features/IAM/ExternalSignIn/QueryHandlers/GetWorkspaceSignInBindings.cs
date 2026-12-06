using LS.Application.Features.IAM.ExternalSignIn.Queries;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.ExternalSignIn.Dtos;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Infrastructure.Features.IAM.ExternalSignIn.QueryHandlers;

/// <summary>Platform staff view of one workspace's bindings, read in that workspace's own scope.</summary>
internal sealed class GetWorkspaceSignInBindings(IServiceScopeFactory scopes, ICurrentActorProvider actor, TimeProvider clock)
    : IRequestHandler<GetWorkspaceSignInBindingsQuery, AppResponse<SignInBindingsResponse>>
{
    public async Task<AppResponse<SignInBindingsResponse>> Handle(
        GetWorkspaceSignInBindingsQuery request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundExecutionContext>().Initialize(request.TenantId, actor.ActorId);
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IIamUnitOfWork>();

        return AppResponses.Success(await SignInBindingListing.ReadAsync(unitOfWork, clock.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false));
    }
}
