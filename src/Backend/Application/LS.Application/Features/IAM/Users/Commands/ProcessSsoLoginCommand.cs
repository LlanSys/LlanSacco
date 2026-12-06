using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.IAM.Users.Commands;

/// <summary>
/// Completes an external sign-in in the current workspace and returns a single-use exchange code. The account is found
/// only by its linked provider key, never by email. With <see cref="InvitationEmail"/> and
/// <see cref="InvitationToken"/> (an account activation link), the provider's verified email must equal the invited
/// account's email; the provider is then linked and the account activated without a password.
/// </summary>
/// <remarks>No cache invalidation: sign-in reads are always fresh.</remarks>
public sealed record ProcessSsoLoginCommand(
    string Provider,
    string ProviderKey,
    string? InvitationEmail = null,
    string? InvitationToken = null,
    string? VerifiedEmail = null) : IRequest<AppResponse<string>>, INoCacheInvalidation;
