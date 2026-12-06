using System.Text.Json;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Creates a short-lived registration challenge. Challenge lifetime is owned by the passkey flow.
public record RequestPasskeyRegistrationOptionsCommand : IRequest<AppResponse<JsonElement>>, INoCacheInvalidation;
