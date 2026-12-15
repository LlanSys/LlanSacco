using LS.Domain.Shared;
using LS.Domain.Shared.Contracts.Common;
using System;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

using LS.Domain.Features.ControlPlane.Tenants.Enums;

namespace LS.Domain.Features.ControlPlane.Tenants.Entities;

public class Tenant : IAuditable, IHasDomainEvents
{
    /// <summary>The seeded host workspace the vendor runs the platform from. It is not a customer workspace.</summary>
    public static readonly Guid PlatformTenantId = Guid.Parse("0194f700-0000-7000-8000-000000000001");

    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>The workspace's URL-safe slug, stored trimmed and lowercase (<see cref="TenantKeys.NormalizeIdentifier"/>).</summary>
    public required string Identifier { get; set => field = TenantKeys.NormalizeIdentifier(value); }
    public required string DisplayName { get; set; }

    /// <summary>The workspace's host name, stored trimmed and lowercase without a trailing dot (<see cref="TenantKeys.NormalizeHostName"/>).</summary>
    public required string HostName { get; set => field = TenantKeys.NormalizeHostName(value); }

    /// <summary>
    /// The canonical browser origin of this tenant's own UI (for example https://jamii.example.com), or null when
    /// the tenant is reached only through a central UI. Requests from this origin always run in this tenant.
    /// </summary>
    public string? DedicatedFrontendOrigin { get; set; }
    public string? ContactEmail { get; set; }

    /// <summary>
    /// The vendor's number for the customer that owns this workspace, the same in every product the customer uses.
    /// Every customer workspace has one. It is a label for matching records and never grants access.
    /// One customer may own several workspaces.
    /// </summary>
    public string? CustomerReference { get; private set; }

    /// <summary>True for every workspace except the platform's own host workspace.</summary>
    public bool IsCustomerWorkspace => Id != PlatformTenantId;

    public void SetCustomerReference(string reference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);

        if (!IsCustomerWorkspace)
        {
            throw new InvalidOperationException("Only customer workspaces can have a customer reference.");
        }

        CustomerReference = reference.Trim().ToUpperInvariant();
    }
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
