using LS.SharedKernel.Dtos.Common;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

public sealed record DeleteRoleCommand(string RoleId, string DeletedBy)
    : IRequest<AppResponse<bool>>, INoCacheInvalidation;
