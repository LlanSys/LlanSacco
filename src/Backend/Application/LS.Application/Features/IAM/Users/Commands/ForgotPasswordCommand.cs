using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using MediatR;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.IAM.Users.Commands;

// No cache invalidation: Creates password recovery state. Recovery challenges are managed directly by IAM.
public sealed record ForgotPasswordCommand(ForgotPasswordRequest Request)
    : IRequest<AppResponse<ForgotPasswordResponse>>, INoCacheInvalidation;
