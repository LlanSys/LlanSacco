using System;
using LS.Domain.Shared;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.ControlPlane.Tenants.Commands;
using LS.Application.Features.ControlPlane.Tenants.Contracts;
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

public partial class AddTenantModuleCommandHandler(
    IControlPlaneUnitOfWork unitOfWork,
    ILogger<AddTenantModuleCommandHandler> logger,
    ICurrentActorProvider actorProvider,
    IWorkspaceAdministratorAccess administratorAccess,
    TimeProvider timeProvider) : IRequestHandler<AddTenantModuleCommand, AppResponse<TenantResponse>>
{
    private readonly IControlPlaneUnitOfWork _unitOfWork = unitOfWork;
    private readonly ILogger<AddTenantModuleCommandHandler> _logger = logger;
    private readonly ICurrentActorProvider _actorProvider = actorProvider;

    public async Task<AppResponse<TenantResponse>> Handle(AddTenantModuleCommand request, CancellationToken cancellationToken)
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

        if (request.Request.ExpiresAt is not null && ModuleDefinition.EssentialKeys.Contains(moduleKey, StringComparer.Ordinal))
        {
            return AppResponses.Failure<TenantResponse>($"Every workspace needs module '{moduleKey}', so it can't have an end date.");
        }

        var now = timeProvider.GetUtcNow();
        var definitions = await _unitOfWork.ModuleDefinitionRepository.ListAsync(ct: cancellationToken).ConfigureAwait(false);

        var existingModule = tenant.Modules.FirstOrDefault(m => string.Equals(m.ModuleKey, moduleKey, StringComparison.OrdinalIgnoreCase));
        var expiresAt = request.Request.ExpiresAt?.ToUniversalTime(); // PostgreSQL only stores UTC.

        // Adding a module the workspace already has, with another end date, changes that date.
        var changesEndDate = existingModule?.IsAvailable(now) == true && existingModule.ExpiresAt != expiresAt;

        if (!changesEndDate && ModuleAssignmentRules.FindEnableProblem(definitions, [.. tenant.Modules], moduleKey, now) is { } problem)
        {
            return AppResponses.Failure<TenantResponse>(problem);
        }

        if (existingModule != null)
        {
            // It was removed or has expired, so adding it again renews it.
            existingModule.IsActive = true;
            existingModule.ExpiresAt = expiresAt;
            existingModule.UpdatedAt = now;
            existingModule.UpdatedBy = _actorProvider.ActorId;
        }
        else
        {
            tenant.Modules.Add(new TenantModule
            {
                Id = Guid.Empty, // EF assigns it. A new row with an id of its own would be saved as a change to an existing one.
                TenantId = tenant.Id,
                ModuleKey = moduleKey,
                IsActive = true,
                ExpiresAt = expiresAt,
                CreatedBy = _actorProvider.ActorId
            });
        }

        await _unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);
        await GrantAccessAsync(tenant.Id, moduleKey, cancellationToken).ConfigureAwait(false);

        ControlPlaneLogDefinitions.LogTenantModuleAdded(_logger, moduleKey, tenant.Id);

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

    private async Task GrantAccessAsync(Guid tenantId, string moduleKey, CancellationToken cancellationToken)
    {
        try
        {
            await administratorAccess.GrantAvailableAsync(tenantId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The module is already committed in ControlPlane. WorkspaceAdministratorAccessWorker retries the roles.
            LogGrantDeferred(_logger, tenantId, moduleKey, exception.GetType().Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Module {ModuleKey} is enabled for workspace {TenantId}; its roles will be updated later ({FailureType}).")]
    private static partial void LogGrantDeferred(ILogger logger, Guid tenantId, string moduleKey, string failureType);
}
