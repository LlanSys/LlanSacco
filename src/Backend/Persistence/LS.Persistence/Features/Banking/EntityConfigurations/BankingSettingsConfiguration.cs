using LS.Domain.Features.Banking.Settings.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Banking.EntityConfigurations;

internal sealed class BankingSettingsConfiguration : IEntityTypeConfiguration<BankingSettings>
{
    public void Configure(EntityTypeBuilder<BankingSettings> builder)
    {
        builder.ToTable("BankingSettings", "banking");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Property(x => x.InterestTaxRate).HasPrecision(5, 2);
        builder.Property(x => x.DividendTaxRate).HasPrecision(5, 2);
        builder.HasIndex(x => x.TenantId).IsUnique();
    }
}
