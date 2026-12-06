using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System;
using System.Collections.Generic;
using System.Text;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Updates MFA challenge or login state. Sign-in and MFA checks use current records.
public sealed record VerifyOtpCommand(VerifyOtpRequest Request) : IRequest<AppResponse<VerifyOtpResponse>>, INoCacheInvalidation;

