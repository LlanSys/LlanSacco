using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System;
using System.Collections.Generic;
using System.Text;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;


// No cache invalidation: Creates an OTP challenge. The OTP flow manages expiry and attempt state directly.
/// <param name="Request">The code to send.</param>
/// <param name="FromServerFlow">
/// True only when the server itself sends the code (forgot password). The public endpoint leaves it false and may then
/// send only a login code, with the sign-in challenge.
/// </param>
public record SendEmailOtpCommand(SendEmailOtpRequest Request, bool FromServerFlow = false) : IRequest<AppResponse<SendEmailOtpResponse>>, INoCacheInvalidation;

