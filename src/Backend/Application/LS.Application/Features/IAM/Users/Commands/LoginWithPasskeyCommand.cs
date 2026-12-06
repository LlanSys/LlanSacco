using System.Text.Json;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Authenticates with a passkey and creates a session. Credential, device and session reads use current state.
public sealed record LoginWithPasskeyCommand(string? Username, System.Guid CorrelationId, JsonElement AssertionResponse) : IRequest<AppResponse<LoginResponse>>, INoCacheInvalidation;
