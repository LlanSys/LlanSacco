using LS.Domain.Features.Banking.Settings.Contracts.Repositories;
using LS.Domain.Features.Banking.Settings.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Common.Repositories;
using LS.Persistence.Features.Banking.DataContext;

namespace LS.Persistence.Features.Banking.Settings.Repositories;

internal sealed class BankingSettingsRepository(BankingDBContext context)
    : Repository<BankingSettings>(context), IBankingSettingsRepository
{
    private readonly BankingDBContext _banking = context;

    public async Task<BankingSettings> GetOrDefaultAsync(CancellationToken cancellationToken)
    {
        var tenantId = _banking.CurrentTenantId;

        return await FirstOrDefaultAsync(settings => settings.TenantId == tenantId, cancellationToken).ConfigureAwait(false)
            ?? new BankingSettings { CreatedBy = ICurrentActorProvider.SystemActor };
    }
}
