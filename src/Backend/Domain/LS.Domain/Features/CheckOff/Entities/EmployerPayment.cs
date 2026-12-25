using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.CheckOff.Entities;

/// <summary>Money an employer paid over for deductions. It lowers what the employer owes, whichever batches it was for.</summary>
public class EmployerPayment : BaseEntity
{
    public Guid EmployerId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly PaidOn { get; set; }

    /// <summary>The bank or payment reference, unique per employer so a payment is not recorded twice.</summary>
    public required string Reference { get; set; }

    public Employer Employer { get; set; } = null!;
}
