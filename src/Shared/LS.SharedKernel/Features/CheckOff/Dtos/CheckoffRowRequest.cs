namespace LS.SharedKernel.Features.CheckOff.Dtos;

/// <summary>One member's deduction. With no split, the member's saved instruction decides where the total goes.</summary>
public sealed record CheckoffRowRequest(
    string PayrollNumber,
    string MemberName,
    decimal Total,
    decimal Savings = 0,
    decimal Shares = 0,
    IReadOnlyList<CheckoffLoanRequest>? Loans = null)
{
    public bool HasSplit => Savings != 0 || Shares != 0 || Loans is { Count: > 0 };
}
