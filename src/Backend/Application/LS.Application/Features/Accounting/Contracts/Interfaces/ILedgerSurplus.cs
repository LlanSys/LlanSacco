using LS.Domain.Shared.ValueObjects;

namespace LS.Application.Features.Accounting.Contracts.Interfaces;

/// <summary>What the organization has earned and can still share out.</summary>
public interface ILedgerSurplus
{
    Task<LedgerSurplus> GetAsync(FinancialYear year, CancellationToken cancellationToken);
}
