using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.IAM.Users.Entities;

/// <summary>
/// A single-use code issued after an external sign-in: either a sign-in exchange code the browser redeems straight
/// after the callback, or a ticket that connects a provider to a signed-in account (<see cref="ConnectionProvider"/>).
/// Only its hash is stored. It is bound to the account's security stamp and workspace, and consuming it marks it
/// deleted in one atomic update, so it works once. Ported from StarterTemplate.
/// </summary>
public sealed class SsoAuthorizationCode : BaseEntity, ISoftDeletable
{
    public required string Hash { get; init; }
    public required string UserId { get; init; }
    public required string SecurityStampHash { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
    public string? ConnectionProvider { get; init; }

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
