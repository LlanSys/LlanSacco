using System;
using LS.Domain.Shared;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.ControlPlane.Tenants.Commands;
using LS.Domain.Features.ControlPlane.Modules.Entities;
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

namespace LS.Infrastructure.Features.ControlPlane.Tenants.CommandHandlers;

public class RemoveTenantModuleCommandHandler(
    IControlPlaneUnitOfWork unitOfWork,
    ILogger<RemoveTenantModuleCommandHandler> logger,
    ICurrentActorProvider actorProvider,
    TimeProvider timeProvider) : IRequestHandler<RemoveTenantModuleCommand, AppResponse<TenantResponse>>
{
    private readonly IControlPlaneUnitOfWork _unitOfWork = unitOfWork;
    private readonly ILogger<RemoveTenantModuleCommandHandler> _logger = logger;
    private readonly ICurrentActorProvider _actorProvider = actorProvider;

    public async Task<AppResponse<TenantResponse>> Handle(RemoveTenantModuleCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request, nameof(request));

        var tenant = await _unitOfWork.TenantRepository.FindAll()
            .AsTracking() // Reads are untracked by default, and an untracked change is never saved.
            .Include(t => t.Modules)
            .FirstOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            .ConfigureAwait(false);

        if (tenant == null)
        {
            return AppResponses.NotFound<TenantResponse>("Tenant not found.");
        }

        var moduleKey = ModuleKeys.Normalize(request.Request.ModuleKey);

        if (ModuleDefinition.EssentialKeys.Contains(moduleKey, StringComparer.Ordinal))
        {
            return AppResponses.Failure<TenantResponse>($"Every workspace needs module '{moduleKey}', so it can't be removed.");
        }

        var existingModule = tenant.Modules.FirstOrDefault(m => string.Equals(m.ModuleKey, moduleKey, StringComparison.OrdinalIgnoreCase));

        if (existingModule != null && existingModule.IsActive)
        {
            var now = timeProvider.GetUtcNow();
            var definitions = await _unitOfWork.ModuleDefinitionRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false);
            var dependents = ModuleAssignmentRules.FindDependents(definitions, [.. tenant.Modules], moduleKey, now);

            if (dependents.Count > 0)
            {
                return AppResponses.Failure<TenantResponse>($"These modules need it, so remove them first: {string.Join(", ", dependents)}.");
            }

            existingModule.IsActive = false;
            existingModule.UpdatedAt = now;
            existingModule.UpdatedBy = _actorProvider.ActorId;

            tenant.RaiseDomainEvent(new LS.Domain.Features.ControlPlane.Tenants.Events.TenantModuleRevokedDomainEvent(tenant.Id, moduleKey));

            await _unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
            ControlPlaneLogDefinitions.LogTenantModuleRemoved(_logger, moduleKey, tenant.Id);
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
            EnabledModules = tenant.Modules.Where(m => m.IsActive).Select(m => m.ModuleKey).ToList(),
            CreatedAt = tenant.CreatedAt,
            UpdatedAt = tenant.UpdatedAt
        };

        return AppResponses.Success(dto);
    }
}
