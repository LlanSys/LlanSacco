using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System;
using System.Collections.Generic;
using System.Text;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Rotates session credentials. Refresh, token and session stores manage their own lifecycle.
public sealed record RefreshTokenCommand(RefreshTokenRequest Request) : IRequest<AppResponse<RefreshTokenResponse>>, INoCacheInvalidation;

