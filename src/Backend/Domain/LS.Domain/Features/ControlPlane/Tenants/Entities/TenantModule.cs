using LS.Domain.Shared;
using LS.Domain.Shared.Contracts.Common;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace LS.Domain.Features.ControlPlane.Tenants.Entities;

public class TenantModule : IAuditable
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }
    
    /// <summary>The module's key, stored trimmed and lowercase (<see cref="ModuleKeys.Normalize"/>).</summary>
    public required string ModuleKey { get; set => field = ModuleKeys.Normalize(value); }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset? ExpiresAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public required string CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    [Timestamp]
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", 
        Justification = "Required by Entity Framework Core for optimistic concurrency control")]
    public byte[] RowVersion { get; set; } = [];

    /// <summary>True while the workspace may use the module: assigned, and not past its end date.</summary>
    public bool IsAvailable(DateTimeOffset now) => IsActive && (ExpiresAt is null || ExpiresAt > now);
}
