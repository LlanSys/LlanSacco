using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Features.IAM.Contracts;
using LS.SharedKernel.Dtos.Common;
using LS.Application.Contracts.Interfaces.Common;

using Microsoft.AspNetCore.Identity;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

internal sealed class RequestPasskeyRegistrationOptions(
    IPasskeyService passkeyService,
    IUserContextService userContext,
    UserManager<AppUser> userManager,
    IIamUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IRequestHandler<RequestPasskeyRegistrationOptionsCommand, AppResponse<JsonElement>>
{
    public async Task<AppResponse<JsonElement>> Handle(RequestPasskeyRegistrationOptionsCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(userContext.GetCurrentContext().AppUserId))
        {
            return AppResponses.Failure<JsonElement>("User must be authenticated to register a passkey.");
        }

        var user = await userManager.Users
            .Include(u => u.Fido2Credentials)
            .FirstOrDefaultAsync(u => u.Id == userContext.GetCurrentContext().AppUserId, cancellationToken).ConfigureAwait(false);

        if (user == null || !user.IsActive || user.IsDeleted || !user.EmailConfirmed)
        {
            return AppResponses.NotFound<JsonElement>("User not found.");
        }

        var options = await passkeyService.RequestNewCredentialAsync(user, user.Fido2Credentials, cancellationToken).ConfigureAwait(false);

        var now = timeProvider.GetUtcNow().UtcDateTime;

        await unitOfWork.PasskeyChallengeRepository
            .ReplaceAsync(
                new PasskeyChallenge
                {
                    Key = PasskeyChallengeKeys.Registration(user.Id),
                    TenantId = user.TenantId,
                    OptionsJson = JsonSerializer.Serialize(options),
                    ExpiresAtUtc = now.Add(PasskeyChallengeKeys.Lifetime),
                    CreatedBy = user.Id
                },
                now,
                cancellationToken)
            .ConfigureAwait(false);

        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        return AppResponses.Success("Registration options generated.", options);
    }
}
