using LS.Application.Features.IAM.ExternalSignIn.Commands;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Infrastructure.Logging;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LS.Infrastructure.Features.IAM.ExternalSignIn.CommandHandlers;

/// <summary>
/// Platform staff release a binding in another workspace, for example a domain claimed by the wrong workspace. The
/// write runs in that workspace's own scope, records the operator and the written reason, and is audited.
/// </summary>
internal sealed class ReleaseSignInBinding(
    IServiceScopeFactory scopes,
    ICurrentActorProvider actor,
    TimeProvider clock,
    ILogger<ReleaseSignInBinding> logger) : IRequestHandler<ReleaseSignInBindingCommand, AppResponse<bool>>
{
    public async Task<AppResponse<bool>> Handle(ReleaseSignInBindingCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var operatorId = actor.ActorId;

        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundExecutionContext>().Initialize(request.TenantId, operatorId);
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IIamUnitOfWork>();

        var binding = await unitOfWork.SignInBindingRepository
            .FirstOrDefaultAsync(item => item.Id == request.BindingId && item.TenantId == request.TenantId, cancellationToken)
            .ConfigureAwait(false);

        if (binding is null)
        {
            return AppResponses.NotFound<bool>("Binding not found.");
        }

        binding.Release(operatorId, clock.GetUtcNow(), request.Reason);
        await unitOfWork.SignInBindingRepository.UpdateAsync(binding, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        SecurityLogDefinitions.LogSecurityEvent(
            logger,
            "SignInBindingReleased",
            operatorId,
            $"{binding.Provider} binding {binding.Id} released from workspace {request.TenantId} by platform staff");

        return AppResponses.Success("Binding released.", true);
    }
}
