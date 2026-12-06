using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using MediatR;

namespace LS.Application.Features.IAM.ExternalSignIn.Commands;

/// <summary>Revokes an unused binding link in the current workspace.</summary>
public sealed record RevokeSignInBindingRequestCommand(Guid RequestId) : IRequest<AppResponse<bool>>, INoCacheInvalidation;
