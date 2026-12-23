using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Accounting.Entities;

/// <summary>
/// Lets one standard approver count as senior for journals up to an amount, from <see cref="EffectiveFrom"/> until it is
/// revoked. It never counts in the top band. Every grant and revocation is kept.
/// </summary>
public class ApproverCeiling : BaseEntity, IRetainedFinancialRecord
{
    /// <summary>The IAM user ID of the approver.</summary>
    public required string UserId { get; set; }

    public decimal MaxAmount { get; set; }

    public required string Reason { get; set; }

    public DateTimeOffset EffectiveFrom { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public string? RevokedBy { get; set; }
}
