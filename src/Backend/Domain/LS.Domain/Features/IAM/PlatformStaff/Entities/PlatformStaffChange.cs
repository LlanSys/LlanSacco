using LS.Domain.Shared.Contracts.Common;

namespace LS.Domain.Features.IAM.PlatformStaff.Entities;

/// <summary>
/// An append-only record of a change to a platform staff member's access: who changed it, why, and the permissions
/// before and after. Owned by the host (platform) tenant.
/// </summary>
public sealed class PlatformStaffChange : IRetainedFinancialRecord
{
    private PlatformStaffChange()
    {
    }

    public PlatformStaffChange(Guid tenantId, string userId, string actorId, string action, string reason,
        string previousPermissionsJson, string currentPermissionsJson, DateTimeOffset now)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("A staff audit requires the platform tenant.", nameof(tenantId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        TenantId = tenantId;
        UserId = userId;
        ActorId = actorId;
        Action = action;
        Reason = reason;
        PreviousPermissionsJson = previousPermissionsJson;
        CurrentPermissionsJson = currentPermissionsJson;
        OccurredAt = now;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid TenantId { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public string ActorId { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public string Reason { get; private set; } = string.Empty;
    public string PreviousPermissionsJson { get; private set; } = "[]";
    public string CurrentPermissionsJson { get; private set; } = "[]";
    public DateTimeOffset OccurredAt { get; private set; }
}