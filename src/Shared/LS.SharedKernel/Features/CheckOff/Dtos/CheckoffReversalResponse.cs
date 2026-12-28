namespace LS.SharedKernel.Features.CheckOff.Dtos;

/// <param name="BatchId">The batch whose lines are reversed, or null for a payment from the employer.</param>
/// <param name="Reference">The batch's or the payment's reference.</param>
/// <param name="Lines">How many lines it covers; none for a payment.</param>
/// <param name="Status">Once carried out, what became of it: Reversed, PartlyReversed or Refused.</param>
/// <param name="WhyYouCannotDecide">Why you may not approve or reject it, or null when you may.</param>
/// <param name="CanRetry">You can try again what is left of it.</param>
public sealed record CheckoffReversalResponse(
    Guid Id,
    Guid? BatchId,
    Guid EmployerId,
    string EmployerName,
    string Reference,
    int Lines,
    decimal Amount,
    decimal ReversedAmount,
    string Reason,
    string RequestedBy,
    DateTimeOffset RequestedAt,
    string Status,
    string? DecidedBy,
    DateTimeOffset? DecidedAt,
    string? DecisionReason,
    string? WhyYouCannotDecide,
    bool CanWithdraw,
    bool CanRetry);
