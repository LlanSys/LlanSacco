namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <summary>When the organization's financial year ends. Implemented by the context holding that setting.</summary>
public interface IFinancialCalendar
{
    /// <summary>1 to 12.</summary>
    Task<int> GetYearEndMonthAsync(CancellationToken cancellationToken);
}
