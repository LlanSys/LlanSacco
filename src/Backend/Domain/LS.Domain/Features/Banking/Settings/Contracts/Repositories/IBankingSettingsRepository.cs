using LS.Domain.Features.Banking.Settings.Entities;
using LS.Domain.Shared.Contracts.Repositories;

namespace LS.Domain.Features.Banking.Settings.Contracts.Repositories;

public interface IBankingSettingsRepository : IRepository<BankingSettings>
{
    /// <summary>The current tenant's settings, or unsaved defaults.</summary>
    Task<BankingSettings> GetOrDefaultAsync(CancellationToken cancellationToken);
}
