using LS.Domain.Shared;
using LS.Domain.Shared.Contracts.Common;
using Microsoft.AspNetCore.Identity;

namespace LS.Domain.Features.IAM.Users.Entities;

public sealed class AppRole : IdentityRole, ISoftDeletable
{
    private string? _moduleKey;
    private string? _templateKey;
    private string[] _pendingOptionalPermissionKeys = [];

    /// <summary>The module whose role template made this role; empty for a role the workspace made itself.</summary>
    public string? ModuleKey { get => _moduleKey; set => _moduleKey = ModuleKeys.NormalizeOptional(value); }

    /// <summary>The role template this role was made from or linked to.</summary>
    public string? TemplateKey { get => _templateKey; set => _templateKey = ModuleKeys.NormalizeOptional(value); }

    /// <summary>The template version last applied to this role; 0 when none has been.</summary>
    public int TemplateVersion { get; set; }

    /// <summary>
    /// Optional permissions the applied template offered while their module was unavailable. Each is granted once, when
    /// its module becomes available, and then leaves this list, so a permission an administrator removes stays removed.
    /// </summary>
    public string[] PendingOptionalPermissionKeys
    {
        get => _pendingOptionalPermissionKeys;
        set => _pendingOptionalPermissionKeys = PermissionKeySet.Normalize(value);
    }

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
