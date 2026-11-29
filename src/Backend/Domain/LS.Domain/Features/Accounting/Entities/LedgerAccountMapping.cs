using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Accounting.Entities;

/// <summary>
/// Accounting-owned ledger accounts for a posting subject: a loan, savings or share product, or the tenant's default
/// payment channel. Source contexts reference the subject by identity only; Accounting resolves the GL accounts here.
/// </summary>
public class LedgerAccountMapping : BaseEntity
{
    public required string Subject { get; set; }

    /// <summary>The product identity, or <see cref="Guid.Empty"/> for a tenant-wide subject such as the default channel.</summary>
    public Guid SubjectId { get; set; }

    public Guid ControlGlAccountId { get; set; }
    public virtual Account? ControlAccount { get; set; }

    /// <summary>Income (loan interest) or expense (savings interest) account where the subject has one.</summary>
    public Guid? InterestGlAccountId { get; set; }
    public virtual Account? InterestAccount { get; set; }

    public string? Description { get; set; }
}
