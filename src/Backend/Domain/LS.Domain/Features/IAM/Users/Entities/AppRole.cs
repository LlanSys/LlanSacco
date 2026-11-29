using LS.Domain.Shared.Contracts.Common;
using Microsoft.AspNetCore.Identity;

namespace LS.Domain.Features.IAM.Users.Entities;

public sealed class AppRole : IdentityRole, ISoftDeletable
{
    /// <summary>The tenant that owns this role. Roles, their permissions and memberships never cross tenants.</summary>
    public Guid TenantId { get; set; }

    public Guid? DepartmentId { get; set; }

    public bool IsDeleted { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    public string? DeletedBy { get; set; }

    public void MarkAsDeleted(string deletedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deletedBy);

        IsDeleted = true;
        DeletedAt = DateTimeOffset.UtcNow;
        DeletedBy = deletedBy;
    }
}
