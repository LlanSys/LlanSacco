using System;
using LS.Domain.Shared;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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

public class AddTenantModuleCommandHandler(
    IControlPlaneUnitOfWork unitOfWork,
    ILogger<AddTenantModuleCommandHandler> logger,
    ICurrentActorProvider actorProvider) : IRequestHandler<AddTenantModuleCommand, AppResponse<TenantResponse>>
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

        var existingModule = tenant.Modules.FirstOrDefault(m => string.Equals(m.ModuleKey, moduleKey, StringComparison.OrdinalIgnoreCase));

        if (existingModule != null)
        {
            // An expired module no longer works, so adding it again renews it.
            if (!existingModule.IsActive || existingModule.ExpiresAt <= DateTimeOffset.UtcNow)
            {
                existingModule.IsActive = true;
                existingModule.ExpiresAt = request.Request.ExpiresAt;
                existingModule.UpdatedAt = DateTimeOffset.UtcNow;
                existingModule.UpdatedBy = _actorProvider.ActorId;
            }
            else
            {
                return AppResponses.Failure<TenantResponse>($"Module '{moduleKey}' is already active for this tenant.");
            }
        }
        else
        {
            tenant.Modules.Add(new TenantModule
            {
                Id = Guid.Empty, // EF assigns it. A new row with an id of its own would be saved as a change to an existing one.
                TenantId = tenant.Id,
                ModuleKey = moduleKey,
                IsActive = true,
                ExpiresAt = request.Request.ExpiresAt,
                CreatedBy = _actorProvider.ActorId
            });
        }

        await _unitOfWork.CompleteAsync(cancellationToken).ConfigureAwait(false);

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
}
