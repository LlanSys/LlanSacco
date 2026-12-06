using System.Diagnostics.CodeAnalysis;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.IAM.ExternalSignIn.Entities;

/// <summary>
/// Binds a workspace to a Microsoft Entra directory (<c>tid</c>) or Google Workspace domain (<c>hd</c>). People from
/// that directory may use that provider to sign in to the workspace, if they already have an account there: LlanSacco
/// never creates accounts from a sign-in. One active binding per provider and directory across the whole database; the
/// key always comes from a validated, signed token, never from typed text. Ported from StarterTemplate.
/// </summary>
public sealed class WorkspaceSignInBinding : BaseEntity, ISoftDeletable
{
    private WorkspaceSignInBinding()
    {
    }

    [SetsRequiredMembers]
    public WorkspaceSignInBinding(
        Guid tenantId,
        string provider,
        string directoryKey,
        string directoryLabel,
        string boundByUserId,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(boundByUserId);

        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("A binding requires a workspace.", nameof(tenantId));
        }

        TenantId = tenantId;
        Provider = provider;
        DirectoryKey = directoryKey;
        DirectoryLabel = string.IsNullOrWhiteSpace(directoryLabel) ? directoryKey : directoryLabel;
        BoundByUserId = boundByUserId;
        BoundAt = now;
        CreatedBy = boundByUserId;
        CreatedAt = now;
    }

    public string Provider { get; private set; } = string.Empty;
    public string DirectoryKey { get; private set; } = string.Empty;
    public string DirectoryLabel { get; private set; } = string.Empty;
    public string BoundByUserId { get; private set; } = string.Empty;
    public DateTimeOffset BoundAt { get; private set; }

    /// <summary>Set only when platform staff released the binding to settle a dispute.</summary>
    public string? ReleaseReason { get; private set; }

    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    public void MarkAsDeleted(string deletedBy) => MarkAsDeleted(deletedBy, DateTimeOffset.UtcNow);

    public void MarkAsDeleted(string deletedBy, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deletedBy);
        IsDeleted = true;
        DeletedAt = now;
        DeletedBy = deletedBy;
    }

    /// <summary>Platform staff release: a soft delete that records the operator's written reason.</summary>
    public void Release(string releasedBy, DateTimeOffset now, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        ReleaseReason = reason.Trim();
        MarkAsDeleted(releasedBy, now);
    }
}
