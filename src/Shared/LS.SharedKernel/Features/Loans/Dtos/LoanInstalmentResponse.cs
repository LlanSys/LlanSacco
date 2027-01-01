namespace LS.SharedKernel.Features.Loans.Dtos;

/// <param name="Status">Upcoming, Due, Overdue or Paid. The amounts of an upcoming one assume everything before it is paid on time.</param>
public sealed record LoanInstalmentResponse(
    int Number,
    DateOnly DueOn,
    decimal Interest,
    decimal Principal,
    decimal Paid,
    string Status)
{
    public decimal Total => Interest + Principal;

    public decimal Unpaid => Total - Paid;
}
