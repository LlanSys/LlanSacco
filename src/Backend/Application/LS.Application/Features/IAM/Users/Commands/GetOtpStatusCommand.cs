using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using System;
using System.Collections.Generic;
using System.Text;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Reads current MFA challenge state from the authoritative store.
public record GetOtpStatusCommand(string UserId) : IRequest<AppResponse<OtpStatusResponse>>, INoCacheInvalidation;
