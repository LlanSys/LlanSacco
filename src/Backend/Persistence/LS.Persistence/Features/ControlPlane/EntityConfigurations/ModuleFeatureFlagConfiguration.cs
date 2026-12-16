using LS.Domain.Features.ControlPlane.Modules.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.ControlPlane.EntityConfigurations;

internal sealed class ModuleFeatureFlagConfiguration : IEntityTypeConfiguration<ModuleFeatureFlag>
{
    public void Configure(EntityTypeBuilder<ModuleFeatureFlag> builder)
    {
        builder.ToTable("ModuleFeatureFlags");
        builder.HasKey(flag => flag.Id);

        builder.HasIndex(flag => new { flag.ScopeTenantId, flag.ModuleKey, flag.Key }).IsUnique();
        builder.Property(flag => flag.ModuleKey).HasMaxLength(80).IsRequired();
        builder.Property(flag => flag.Key).HasMaxLength(120).IsRequired();
        builder.Property(flag => flag.Name).HasMaxLength(120).IsRequired();

        builder.Property(flag => flag.CreatedBy).HasMaxLength(128).IsRequired();
        builder.Property(flag => flag.UpdatedBy).HasMaxLength(128);
        builder.Property(flag => flag.RowVersion).IsRowVersion();
    }
}
