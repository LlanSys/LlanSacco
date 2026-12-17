using LS.Application.Contracts.Interfaces.Common;
using LS.Domain.Shared;
using System;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Features.ControlPlane.Tenants.Commands;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.ControlPlane.Tenants;
using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.SharedKernel.Dtos.Common;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using LS.SharedKernel.Extensions;
using LS.Infrastructure.Logging;
using LS.Domain.Shared.Contracts.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Application.Features.ControlPlane.Tenants.Contracts;

namespace LS.Infrastructure.Features.ControlPlane.Tenants.CommandHandlers;

public class CreateTenantCommandHandler(
    IControlPlaneUnitOfWork unitOfWork,
    ILogger<CreateTenantCommandHandler> logger,
    IEncryptionService encryptionService,
    IStampProvisioner stampProvisioner,
    ICurrentActorProvider actorProvider) : IRequestHandler<CreateTenantCommand, AppResponse<TenantResponse>>
{
    private readonly IControlPlaneUnitOfWork _unitOfWork = unitOfWork;
    private readonly ILogger<CreateTenantCommandHandler> _logger = logger;
    private readonly IEncryptionService _encryptionService = encryptionService;
    private readonly IStampProvisioner _stampProvisioner = stampProvisioner;
    private readonly ICurrentActorProvider _actorProvider = actorProvider;

    public async Task<AppResponse<TenantResponse>> Handle(CreateTenantCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));
        ArgumentNullException.ThrowIfNull(request.Request, nameof(request.Request));

        var req = request.Request;
        var identifier = TenantKeys.NormalizeIdentifier(req.Identifier);
        var hostName = TenantKeys.NormalizeHostName(req.HostName);
        var existingTenant = await _unitOfWork.TenantRepository.AnyAsync(t => t.Identifier == identifier || t.HostName == hostName, cancellationToken).ConfigureAwait(false);

        if (existingTenant)
        {
            return AppResponses.Conflict<TenantResponse>("A tenant with this identifier or hostname already exists.");
        }

        var stamp = await _unitOfWork.DeploymentStampRepository.FirstOrDefaultAsync(s => s.Id == req.DeploymentStampId, cancellationToken).ConfigureAwait(false);

        if (stamp == null)
        {
            return AppResponses.NotFound<TenantResponse>("The specified Deployment Stamp does not exist.");
        }

        SubscriptionTier parsedTier;
        try
        {
            parsedTier = req.SubscriptionTier.ToEnum<SubscriptionTier>();
        }
        catch (ArgumentException)
        {
            return AppResponses.Failure<TenantResponse>("Invalid Subscription Tier.");
        }

        if (!string.IsNullOrWhiteSpace(req.CustomerReference)
            && await CustomerReferenceCheck.FindProblemAsync(_unitOfWork, req.CustomerReference, cancellationToken).ConfigureAwait(false) is { } problem)
        {
            return AppResponses.Failure<TenantResponse>(problem);
        }

        var tenant = new Tenant
        {
            Identifier = identifier,
            DisplayName = req.DisplayName,
            HostName = hostName,
            ContactEmail = req.ContactEmail,
            MaxUsers = req.MaxUsers,
            SubscriptionTier = parsedTier,
            DeploymentStampId = req.DeploymentStampId,
            DatabaseProvider = req.DatabaseProvider,
            DatabaseConnectionString = !string.IsNullOrWhiteSpace(req.DatabaseConnectionString) 
                ? _encryptionService.Encrypt(req.DatabaseConnectionString) 
                : null,
            CreatedBy = _actorProvider.ActorId,
        };
        
        // Without these nobody could sign in and use the workspace; the rest are assigned by an operator.
        foreach (var moduleKey in ModuleDefinition.EssentialKeys)
        {
            tenant.Modules.Add(new TenantModule
            {
                Id = Guid.CreateVersion7(),
                TenantId = tenant.Id,
                ModuleKey = moduleKey,
                IsActive = true,
                CreatedBy = _actorProvider.ActorId
            });
        }

        tenant.SetCustomerReference(string.IsNullOrWhiteSpace(req.CustomerReference)
            ? CustomerReferenceFormat.Create(tenant.CreatedAt, await _unitOfWork.TenantRepository.NextCustomerNumberAsync(cancellationToken).ConfigureAwait(false))
            : req.CustomerReference);

        await _unitOfWork.TenantRepository.CreateAsync(tenant, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

        ControlPlaneLogDefinitions.LogTenantCreated(_logger, tenant.Id, tenant.Identifier);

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


