namespace LS.SharedKernel.Features.CheckOff.Dtos;

/// <summary>A posted batch raises what the employer owes, and a payment lowers it. A reversal has the opposite sign.</summary>
/// <param name="PaymentId">The payment, when the line is one that can be reversed.</param>
public sealed record EmployerStatementLine(
    DateTimeOffset Date, string Description, string Reference, decimal Deducted, decimal Paid, Guid? PaymentId = null);
