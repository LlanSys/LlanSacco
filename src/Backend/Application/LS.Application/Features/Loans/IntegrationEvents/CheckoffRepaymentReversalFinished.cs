namespace LS.Application.Features.Loans.IntegrationEvents;

/// <summary>Banking answered, so a checkoff repayment that waited for it is reversed, or stands.</summary>
/// <param name="Refusal">Why it stands, or null when it is reversed.</param>
public sealed record CheckoffRepaymentReversalFinished(Guid TenantId, string ReceiptNumber, string DecidedBy, string? Refusal);
