using System.Text.Json;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using MediatR;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

/// <summary>
/// Issues passkey sign-in options. They never depend on an account: the browser offers the passkeys it holds for this
/// domain (an empty <c>allowCredentials</c>), so an anonymous caller cannot learn which user names or emails exist.
/// The account is checked only when the passkey comes back, in <see cref="LoginWithPasskey"/>.
/// </summary>
internal sealed class RequestPasskeyLoginOptions(
    IPasskeyService passkeyService,
    IIamUnitOfWork unitOfWork,
    ICurrentTenantProvider tenantProvider,
    TimeProvider timeProvider) : IRequestHandler<RequestPasskeyLoginOptionsCommand, AppResponse<PasskeyLoginOptionsResponse>>
{
    public async Task<AppResponse<PasskeyLoginOptionsResponse>> Handle(
        RequestPasskeyLoginOptionsCommand request,
        CancellationToken cancellationToken)
    {
        var options = await passkeyService.RequestAssertionAsync(cancellationToken).ConfigureAwait(false);
        var correlationId = Guid.NewGuid();

        var now = timeProvider.GetUtcNow().UtcDateTime;

        await unitOfWork.PasskeyChallengeRepository
            .ReplaceAsync(
                new PasskeyChallenge
                {
                    Key = PasskeyChallengeKeys.Assertion(correlationId),
                    TenantId = tenantProvider.TenantId,
                    OptionsJson = JsonSerializer.Serialize(options),
                    ExpiresAtUtc = now.Add(PasskeyChallengeKeys.Lifetime),
                    CreatedBy = ICurrentActorProvider.SystemActor
                },
                now,
                cancellationToken)
            .ConfigureAwait(false);

        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        return AppResponses.Success("Login options generated.", new PasskeyLoginOptionsResponse(options, correlationId));
    }
}
