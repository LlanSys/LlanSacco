using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.IAM.Users.Entities;

/// <summary>
/// A challenge issued for one passkey registration or sign-in. Using it marks it deleted in one atomic
/// update, so it works once, like <see cref="SsoAuthorizationCode"/>. Long-expired challenges are purged.
/// </summary>
public sealed class PasskeyChallenge : BaseEntity, ISoftDeletable
{
    public required string Key { get; init; }
    public required string OptionsJson { get; init; }
    public DateTime ExpiresAtUtc { get; init; }

    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    public void MarkAsDeleted(string deletedBy)
    {
        IsDeleted = true;
        DeletedAt = DateTimeOffset.UtcNow;
        DeletedBy = deletedBy;
    }
}
