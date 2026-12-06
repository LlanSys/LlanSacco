using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Consumes a one-time authorization code and issues session credentials. Code and session stores manage their own lifecycle.
public sealed record ExchangeSsoCodeCommand(string Code) : IRequest<AppResponse<LoginResponse>>, INoCacheInvalidation;
