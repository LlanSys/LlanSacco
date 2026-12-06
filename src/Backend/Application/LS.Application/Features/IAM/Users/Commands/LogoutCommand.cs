using LS.SharedKernel.Dtos.Common;
using MediatR;
using System;
using System.Collections.Generic;
using System.Text;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Revokes the current session. Session checks and current-user reads use active IAM state.
public sealed record LogoutCommand : IRequest<AppResponse<bool>>, INoCacheInvalidation;

