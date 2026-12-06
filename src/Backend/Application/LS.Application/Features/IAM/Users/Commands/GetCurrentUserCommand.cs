using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System;
using System.Collections.Generic;
using System.Text;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Reads the active user and session context. Current identity and grants are deliberately fresh.
public sealed record GetCurrentUserCommand : IRequest<AppResponse<CurrentUserResponse>>, INoCacheInvalidation;

