namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <param name="ForYear">Income less expenses in the year; negative is a loss.</param>
/// <param name="Undistributed">Every surplus up to the end of the year that has not been paid out or moved to reserves.</param>
public sealed record LedgerSurplus(decimal ForYear, decimal Undistributed);
