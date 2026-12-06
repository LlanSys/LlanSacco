using LS.Application.Features.IAM.Users.Commands;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.Infrastructure.Features.IAM.Users.Security;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

/// <summary>
/// Completes an external sign-in and issues a single-use exchange code. Accounts are found only by their linked
/// provider key: nothing links or creates an account by email. An administrator or employee accepts their activation
/// link with Microsoft or Google only when the provider proves the invited email address. Ported from StarterTemplate
/// and merged with LlanSacco's activation links.
/// </summary>
internal sealed partial class ProcessSsoLogin(
    UserManager<AppUser> users,
    ICurrentTenantProvider tenantScope,
    IIamUnitOfWork iam,
    SsoCodeStore codes,
    ILogger<ProcessSsoLogin> logger) : IRequestHandler<ProcessSsoLoginCommand, AppResponse<string>>
{
    internal const string UseEstablishedMethod =
        "Use your established sign-in method, or connect this provider from your account security page.";

    internal const string InvitationUnavailable =
        "This invitation is unavailable. If you already accepted it, sign in to continue.";

    internal const string EmailNotProven = "The external account could not prove the invited email address.";

    public async Task<AppResponse<string>> Handle(ProcessSsoLoginCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.Provider is not ("EntraId" or "Google"))
        {
            return AppResponses.Failure<string>("External sign-in is unavailable.");
        }

        AppUser? user;

        if (command.InvitationEmail is not null)
        {
            var accepted = await AcceptInvitationAsync(command, cancellationToken).ConfigureAwait(false);

            if (!accepted.IsSuccess)
            {
                return AppResponses.Failure<string>(accepted.Error ?? AppError.BusinessRule(InvitationUnavailable));
            }

            user = accepted.Data;
        }
        else
        {
            user = await users.FindByLoginAsync(command.Provider, command.ProviderKey).ConfigureAwait(false);
        }

        if (user is null || user.TenantId != tenantScope.TenantId || !user.IsActive || user.IsDeleted || !user.EmailConfirmed
            || await users.IsLockedOutAsync(user).ConfigureAwait(false))
        {
            LogExternalSignInRefused(logger, command.Provider, tenantScope.TenantId);
            return AppResponses.Failure<string>(AppError.BusinessRule(UseEstablishedMethod));
        }

        return AppResponses.Success(await codes.IssueAsync(user, null, cancellationToken).ConfigureAwait(false));
    }

    private async Task<AppResponse<AppUser>> AcceptInvitationAsync(ProcessSsoLoginCommand command, CancellationToken cancellationToken)
    {
        var account = await users.FindByEmailAsync(command.InvitationEmail!).ConfigureAwait(false);

        if (account is null || string.IsNullOrEmpty(command.InvitationToken)
            || !await PasswordResetLink.IsActivationTokenAsync(users, account, command.InvitationToken).ConfigureAwait(false))
        {
            return AppResponses.Failure<AppUser>(AppError.BusinessRule(InvitationUnavailable));
        }

        if (string.IsNullOrWhiteSpace(command.VerifiedEmail)
            || !string.Equals(command.VerifiedEmail.Trim(), account.Email, StringComparison.OrdinalIgnoreCase))
        {
            return AppResponses.Failure<AppUser>(AppError.BusinessRule(EmailNotProven));
        }

        var linked = await users.FindByLoginAsync(command.Provider, command.ProviderKey).ConfigureAwait(false);

        if (linked is not null && linked.Id != account.Id)
        {
            return AppResponses.Failure<AppUser>(AppError.Conflict("This external account is already connected to another account."));
        }

        var accountId = account.Id;
        var result = await iam.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                var current = await users.FindByIdAsync(accountId).ConfigureAwait(false);

                if (current is null)
                {
                    return AppResponses.Failure<AppUser>(AppError.BusinessRule(InvitationUnavailable));
                }

                if (linked is null)
                {
                    var added = await users.AddLoginAsync(current, new UserLoginInfo(command.Provider, command.ProviderKey, command.Provider))
                        .ConfigureAwait(false);

                    if (!added.Succeeded)
                    {
                        return AppResponses.Failure<AppUser>(AppError.BusinessRule("The external account could not be connected."));
                    }
                }

                // The person signs in with the provider instead of setting a password. Rotating the stamp retires the
                // activation link, so it can't be used again for either path.
                current.RequirePasswordChange = false;
                var rotated = await users.UpdateSecurityStampAsync(current).ConfigureAwait(false);

                return rotated.Succeeded
                    ? AppResponses.Success(current)
                    : AppResponses.Failure<AppUser>(AppError.BusinessRule(InvitationUnavailable));
            },
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess)
            .ConfigureAwait(false);

        if (result.IsSuccess)
        {
            LogInvitationAcceptedWithProvider(logger, accountId, command.Provider, tenantScope.TenantId);
        }

        return result;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Account {UserId} accepted its activation link with {Provider} in workspace {TenantId}.")]
    private static partial void LogInvitationAcceptedWithProvider(ILogger logger, string userId, string provider, Guid tenantId);

    [LoggerMessage(Level = LogLevel.Information, Message = "External sign-in with {Provider} found no usable linked account in workspace {TenantId}.")]
    private static partial void LogExternalSignInRefused(ILogger logger, string provider, Guid tenantId);
}
