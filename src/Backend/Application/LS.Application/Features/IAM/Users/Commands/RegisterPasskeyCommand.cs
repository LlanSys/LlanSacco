using System.Text.Json;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Writes a passkey. Passkey lists use a fresh authenticated read.
public record RegisterPasskeyCommand(JsonElement AttestationResponse) : IRequest<AppResponse<bool>>, INoCacheInvalidation;
