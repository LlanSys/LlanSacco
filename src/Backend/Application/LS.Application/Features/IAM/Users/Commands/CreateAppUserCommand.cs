using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System;
using System.Collections.Generic;
using System.Text;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;


// No cache invalidation: Creates an identity and may link a member or employee. These administrative reads bypass caching.
public sealed record CreateAppUserCommand(CreateAppUserRequest Request, string UserId)
    : IRequest<AppResponse<AppUserResponse>>, INoCacheInvalidation;

