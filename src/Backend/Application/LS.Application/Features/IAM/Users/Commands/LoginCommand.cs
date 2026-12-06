using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System;
using System.Collections.Generic;
using System.Text;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Authenticates the user and records session/device state. Security and device reads use current data.
public sealed record LoginCommand(LoginRequest LoginRequest) : IRequest<AppResponse<LoginResponse>>, INoCacheInvalidation;
