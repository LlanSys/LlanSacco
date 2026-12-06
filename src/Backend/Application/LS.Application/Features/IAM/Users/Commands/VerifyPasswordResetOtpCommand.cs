using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Consumes or updates password recovery state. IAM manages recovery challenge lifetime.
public sealed record VerifyPasswordResetOtpCommand(VerifyPasswordResetOtpRequest Request)
    : IRequest<AppResponse<PasswordResetOtpVerificationResponse>>, INoCacheInvalidation;
