using LS.Application.Contracts.Interfaces.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using MediatR;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Changes credentials and invalidates sessions according to IAM policy. Authentication and session reads use their own lifecycle.
public sealed record ChangePasswordCommand(ChangePasswordRequest Request) : IRequest<AppResponse<bool>>, INoCacheInvalidation;
