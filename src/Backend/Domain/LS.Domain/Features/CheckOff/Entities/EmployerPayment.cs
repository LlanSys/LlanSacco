using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.CheckOff.Entities;

/// <summary>Money an employer paid over for deductions. It lowers what the employer owes, whichever batches it was for.</summary>
public class EmployerPayment : BaseEntity
{
    public Guid EmployerId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly PaidOn { get; set; }

    /// <summary>The bank or payment reference, unique per employer among payments that stand, so none is recorded twice.</summary>
    public required string Reference { get; set; }

    /// <summary>Set once, when the payment was recorded by mistake and is reversed.</summary>
    public DateTimeOffset? ReversedAt { get; set; }

    public Employer Employer { get; set; } = null!;
}
