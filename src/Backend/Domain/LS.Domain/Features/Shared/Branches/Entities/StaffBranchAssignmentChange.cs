using LS.Domain.Features.Shared.Branches.Enums;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Shared.Branches.Entities;

/// <summary>An append-only record of one change to a staff user's branch assignments: who, what, when.</summary>
public sealed class StaffBranchAssignmentChange : BaseEntity
{
    public string UserId { get; private set; } = string.Empty;
    public Guid BranchId { get; private set; }
    public StaffBranchAssignmentChangeKind Kind { get; private set; }
    public string ChangedBy { get; private set; } = string.Empty;
    public DateTimeOffset ChangedAt { get; private set; }

    private StaffBranchAssignmentChange()
    {
    }

    public static StaffBranchAssignmentChange Record(
        Guid tenantId, string userId, Guid branchId, StaffBranchAssignmentChangeKind kind, string changedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(changedBy);

        return new StaffBranchAssignmentChange
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            UserId = userId.Trim(),
            BranchId = branchId,
            Kind = kind,
            ChangedBy = changedBy.Trim(),
            ChangedAt = DateTimeOffset.UtcNow,
            CreatedBy = changedBy.Trim()
        };
    }
}
