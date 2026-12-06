using FluentValidation;
using LS.Application.Utilities;
using LS.Domain.Features.ControlPlane.Auditing.Entities;
using LS.Domain.Features.ControlPlane.Auditing.Enums;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Auditing.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Contracts.Interfaces.Common;

namespace LS.Application.Features.ControlPlane.Auditing.Commands;

public record StartImpersonationCommand(Guid TargetTenantId, string Reason, int DurationHours = 1) : IRequest<AppResponse<ImpersonationRecordResponse>>, INoCacheInvalidation;

internal sealed class StartImpersonationCommandHandler(
    IControlPlaneUnitOfWork unitOfWork,
    ICurrentActorProvider actorProvider,
    TimeProvider timeProvider,
    ILogger<StartImpersonationCommandHandler> logger)
    : IRequestHandler<StartImpersonationCommand, AppResponse<ImpersonationRecordResponse>>
{
    public async Task<AppResponse<ImpersonationRecordResponse>> Handle(StartImpersonationCommand request, CancellationToken cancellationToken)
    {
        var tenant = await unitOfWork.TenantRepository.FindByIdAsync(request.TargetTenantId, cancellationToken).ConfigureAwait(false);
        if (tenant == null)
        {
            return AppResponses.NotFound<ImpersonationRecordResponse>("Tenant not found");
        }

        var expiryTime = timeProvider.GetUtcNow().AddHours(request.DurationHours);
        var actorName = actorProvider.ActorId;

        var record = new ImpersonationRecord
        {
            ActorId = actorProvider.ActorId,
            ActorName = actorName,
            TargetTenantId = tenant.Id,
            TargetTenantName = tenant.DisplayName,
            Reason = request.Reason,
            ExpiryTime = expiryTime,
            Status = ImpersonationRecordStatus.Active,
            CreatedBy = actorProvider.ActorId
        };

        await unitOfWork.ImpersonationRecordRepository.CreateAsync(record, cancellationToken).ConfigureAwait(false);
        await unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        LogDefinitions.LogImpersonationStarted(logger, actorProvider.ActorId, request.TargetTenantId, expiryTime, request.Reason);

        return AppResponses.Success(new ImpersonationRecordResponse(
            record.Id,
            record.ActorId,
            record.ActorName,
            record.TargetTenantId,
            record.TargetTenantName,
            record.Reason,
            record.CreatedAt,
            record.ExpiryTime,
            record.Status.ToString()
        ));
    }
}
