namespace LS.SharedKernel.Features.Loans.Dtos;

/// <param name="Title">The kind as people read it: a repayment or a guarantor recovery.</param>
public sealed record LoanPaymentResponse(
    Guid Id,
    string Title,
    string ReceiptNumber,
    DateTimeOffset PaidAt,
    decimal Interest,
    decimal Principal,
    decimal Total,
    bool IsReversed);
