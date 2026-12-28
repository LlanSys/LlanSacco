namespace LS.SharedKernel.Features.CheckOff.Dtos;

/// <param name="Problem">Why the line, or the rest of it, was not reversed.</param>
public sealed record CheckoffReversalLineResponse(
    Guid Id, string PayrollNumber, string MemberName, decimal Amount, decimal ReversedAmount, string Status, string? Problem);
