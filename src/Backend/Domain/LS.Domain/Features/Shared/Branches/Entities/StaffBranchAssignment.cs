using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Shared.Branches.Entities;

/// <summary>
/// Links a staff user to a branch. <see cref="UserId"/> is the IAM user id, an identity reference only, so branch scope
/// works with HR switched off. Removal is a soft delete, and every change is recorded in
/// <see cref="StaffBranchAssignmentChange"/>.
/// </summary>
public sealed class StaffBranchAssignment : BaseEntity, ISoftDeletable
{
    public const int UserIdMaxLength = 100;

    public string UserId { get; private set; } = string.Empty;
    public Guid BranchId { get; private set; }
    public bool IsPrimary { get; private set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    private StaffBranchAssignment()
    {
    }

    public static StaffBranchAssignment Create(Guid tenantId, string userId, Guid branchId, bool isPrimary, string createdBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(createdBy);

        return new StaffBranchAssignment
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenantId,
            UserId = userId.Trim(),
            BranchId = branchId,
            IsPrimary = isPrimary,
            CreatedBy = createdBy.Trim()
        };
    }

    public void SetPrimary(bool isPrimary, string updatedBy)
    {
        IsPrimary = isPrimary;
        SetUpdatedInfo(updatedBy);
    }

    public void MarkAsDeleted(string deletedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deletedBy);

        IsDeleted = true;
        IsPrimary = false;
        DeletedAt = DateTimeOffset.UtcNow;
        DeletedBy = deletedBy.Trim();
        SetUpdatedInfo(deletedBy);
    }
}
