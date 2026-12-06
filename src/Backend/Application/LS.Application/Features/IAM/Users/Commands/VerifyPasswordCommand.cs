using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System;
using System.Collections.Generic;
using System.Text;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Checks credentials in the live IAM store. This verification bypasses query caching.
public sealed record VerifyPasswordCommand(VerifyPasswordRequest Request) : IRequest<AppResponse<bool>>, INoCacheInvalidation;

