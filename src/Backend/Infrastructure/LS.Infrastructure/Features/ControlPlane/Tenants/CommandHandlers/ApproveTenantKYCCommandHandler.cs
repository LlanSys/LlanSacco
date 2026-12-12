using System;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Features.ControlPlane.Tenants.Commands;
using LS.Application.Features.ControlPlane.Tenants.Contracts;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Logging;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using LS.SharedKernel.Extensions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LS.Infrastructure.Features.ControlPlane.Tenants.CommandHandlers;

public class ApproveTenantKYCCommandHandler(
    IControlPlaneUnitOfWork unitOfWork,
    ILogger<ApproveTenantKYCCommandHandler> logger,
    IStampProvisioner stampProvisioner,
    ICurrentActorProvider actorProvider,
    TimeProvider timeProvider) : IRequestHandler<ApproveTenantKYCCommand, AppResponse<TenantResponse>>
{
    private readonly IControlPlaneUnitOfWork _unitOfWork = unitOfWork;
    private readonly ILogger<ApproveTenantKYCCommandHandler> _logger = logger;
    private readonly IStampProvisioner _stampProvisioner = stampProvisioner;
    private readonly ICurrentActorProvider _actorProvider = actorProvider;
    private readonly TimeProvider _timeProvider = timeProvider;

    /// <summary>How long the provisioning workflow has to report before the attempt is marked failed.</summary>
    internal static readonly TimeSpan ProvisioningTimeout = TimeSpan.FromHours(2);

    public async Task<AppResponse<TenantResponse>> Handle(ApproveTenantKYCCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var tenant = await _unitOfWork.TenantRepository.FindByIdAsync(request.TenantId, cancellationToken).ConfigureAwait(false);

        if (tenant == null)
        {
            return AppResponses.NotFound<TenantResponse>("Tenant not found.");
        }

        if (tenant.Status != TenantStatus.PendingKYC)
        {
            return AppResponses.Failure<TenantResponse>($"Cannot approve KYC from status {tenant.Status}.");
        }

        var stamp = await _unitOfWork.DeploymentStampRepository.FirstOrDefaultAsync(s => s.Id == tenant.DeploymentStampId, cancellationToken).ConfigureAwait(false);

        if (stamp == null)
        {
            return AppResponses.Failure<TenantResponse>("Deployment stamp for this tenant could not be found.");
        }

        tenant.ApproveKYC(_actorProvider.ActorId);

        if (stamp.IsolationTier == IsolationTier.Isolated)
        {
            var operationId = tenant.BeginProvisioning(_timeProvider.GetUtcNow(), ProvisioningTimeout);

            // Persist the attempt before dispatching, so the workflow can never report an attempt the
            // control plane does not know about yet.
            await _unitOfWork.TenantRepository.UpdateAsync(tenant, cancellationToken).ConfigureAwait(false);
            await _unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                await _stampProvisioner.ProvisionIsolatedStampAsync(
                    tenant.Id,
                    operationId,
                    stamp.Id,
                    stamp.TargetResourceGroup,
                    cancellationToken)
                    .ConfigureAwait(false);

                ControlPlaneLogDefinitions.LogStampProvisioningDispatched(_logger, tenant.Id, stamp.Name);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                ControlPlaneLogDefinitions.LogStampProvisioningFailed(_logger, tenant.Id, ex);

                tenant.MarkAsProvisioningFailed();

                try
                {
                    await _unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (DbUpdateConcurrencyException)
                {
                    // An authenticated provisioning result won the race with the failed dispatch response.
                    ControlPlaneLogDefinitions.LogStampProvisioningFailed(_logger, tenant.Id, ex);
                }
            }
        }
        else
        {
            // A shared stamp has no infrastructure to provision, so the tenant goes straight to Active.
            tenant.MarkAsActive();
            await _unitOfWork.TenantRepository.UpdateAsync(tenant, cancellationToken).ConfigureAwait(false);
            await _unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }

        var dto = new TenantResponse
        {
            Id = tenant.Id,
            Identifier = tenant.Identifier,
            DisplayName = tenant.DisplayName,
            HostName = tenant.HostName,
            ContactEmail = tenant.ContactEmail,
            CustomerReference = tenant.CustomerReference,
            MaxUsers = tenant.MaxUsers,
            SubscriptionTier = tenant.SubscriptionTier.ToDisplayString(),
            Status = tenant.Status.ToDisplayString(),
            DeploymentStampId = tenant.DeploymentStampId,
            DatabaseProvider = tenant.DatabaseProvider,
            DatabaseConnectionString = tenant.DatabaseConnectionString != null ? "********" : null,
            CreatedAt = tenant.CreatedAt,
            UpdatedAt = tenant.UpdatedAt
        };

        return AppResponses.Success(dto);
    }
}
