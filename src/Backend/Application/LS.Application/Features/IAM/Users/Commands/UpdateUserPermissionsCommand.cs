using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

public sealed record UpdateUserPermissionsCommand(string UserId, UpdateUserPermissionsRequest Request, string UpdatedBy)
    : IRequest<AppResponse<UserPermissionsResponse>>, INoCacheInvalidation;
