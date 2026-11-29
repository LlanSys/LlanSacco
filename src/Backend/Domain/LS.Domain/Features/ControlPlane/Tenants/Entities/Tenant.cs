using LS.Domain.Shared.Contracts.Common;
using System;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

using LS.Domain.Features.ControlPlane.Tenants.Enums;

namespace LS.Domain.Features.ControlPlane.Tenants.Entities;

public class Tenant : IAuditable, IHasDomainEvents
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Identifier { get; set; } // URL-safe slug
    public required string DisplayName { get; set; }
    public required string HostName { get; set; }

    /// <summary>
    /// The canonical browser origin of this tenant's own UI (for example https://jamii.example.com), or null when
    /// the tenant is reached only through a central UI. Requests from this origin always run in this tenant.
    /// </summary>
    public string? DedicatedFrontendOrigin { get; set; }
    public string? ContactEmail { get; set; }
    public int MaxUsers { get; set; }
    public SubscriptionTier SubscriptionTier { get; set; }
    public TenantStatus Status { get; set; } = TenantStatus.PendingKYC;

    public void ApproveKYC(string actorId)
    {
        if (Status != TenantStatus.PendingKYC)
            throw new InvalidOperationException($"Cannot approve KYC from status {Status}");

        Status = TenantStatus.PendingProvisioning;
        UpdatedBy = actorId;
        UpdatedAt = DateTimeOffset.UtcNow; // We will use TimeProvider in application layer, but here standard fallback
    }

    public void MarkAsProvisioning()
    {
        if (Status != TenantStatus.PendingProvisioning)
            throw new InvalidOperationException($"Cannot start provisioning from status {Status}");
            
        Status = TenantStatus.Provisioning;
    }

    /// <summary>
    /// Starts a new provisioning attempt. Only a result carrying this operation ID, reported before the
    /// deadline, can complete it; older attempts and late reports are rejected.
    /// </summary>
    public Guid BeginProvisioning(DateTimeOffset now, TimeSpan timeout)
    {
        if (timeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(timeout));

        MarkAsProvisioning();
        ProvisioningOperationId = Guid.CreateVersion7();
        ProvisioningDeadline = now.Add(timeout);
        return ProvisioningOperationId.Value;
    }

    /// <summary>
    /// True when the tenant is provisioning without a tracked attempt, or the attempt's deadline has passed.
    /// </summary>
    public bool IsProvisioningExpired(DateTimeOffset now)
    {
        return Status == TenantStatus.Provisioning
            && (ProvisioningOperationId is null || (ProvisioningDeadline is { } deadline && deadline <= now));
    }

    public void MarkAsActive()
    {
        Status = TenantStatus.Active;
    }
    
    public void Suspend()
    {
        Status = TenantStatus.Suspended;
    }

    public void MarkAsProvisioningFailed()
    {
        Status = TenantStatus.ProvisioningFailed;
    }
    private readonly System.Collections.Generic.List<IDomainEvent> _domainEvents = [];
    public System.Collections.Generic.IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    public void RaiseDomainEvent(IDomainEvent domainEvent)
    {
        _domainEvents.Add(domainEvent);
    }

    public void ClearDomainEvents()
    {
        _domainEvents.Clear();
    }

    public Guid DeploymentStampId { get; set; }
    public DeploymentStamp? DeploymentStamp { get; set; }

    public string? DatabaseProvider { get; set; }
    public string? DatabaseConnectionString { get; set; }

    /// <summary>The current isolated-stamp provisioning attempt, if one was dispatched.</summary>
    public Guid? ProvisioningOperationId { get; set; }

    /// <summary>When the current provisioning attempt times out and is marked failed.</summary>
    public DateTimeOffset? ProvisioningDeadline { get; set; }

    /// <summary>The HTTPS origin of the workspace's own frontend on its isolated stamp.</summary>
    public string? ClientOrigin { get; set; }

    public ICollection<TenantModule> Modules { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    [Timestamp]
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", 
        Justification = "Required by Entity Framework Core for optimistic concurrency control")]
    public byte[] RowVersion { get; set; } = [];
}
