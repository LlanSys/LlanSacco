using System.Text.Json;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Creates a short-lived authentication challenge. Challenge lifetime is owned by the passkey flow.
public record RequestPasskeyLoginOptionsCommand(string? Username) : IRequest<AppResponse<PasskeyLoginOptionsResponse>>, INoCacheInvalidation;
