using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.SharedKernel.Features.IAM.ExternalSignIn.Dtos;

namespace LS.Application.Features.IAM.ExternalSignIn.Commands;

/// <summary>
/// Gate 1 of binding: a workspace administrator creates a single-use, expiring binding link for a provider.
/// </summary>
public sealed record RequestSignInBindingCommand(string Provider)
    : IRequest<AppResponse<SignInBindingLinkResponse>>, INoCacheInvalidation;
