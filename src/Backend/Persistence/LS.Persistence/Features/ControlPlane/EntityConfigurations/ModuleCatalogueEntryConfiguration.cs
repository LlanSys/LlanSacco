using LS.Domain.Features.ControlPlane.Modules.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.ControlPlane.EntityConfigurations;

internal sealed class ModuleCatalogueEntryConfiguration : IEntityTypeConfiguration<ModuleCatalogueEntry>
{
    public void Configure(EntityTypeBuilder<ModuleCatalogueEntry> builder)
    {
        builder.ToTable("ModuleCatalogue");
        builder.HasKey(entry => entry.Id);

        builder.Property(entry => entry.Key).HasMaxLength(160).IsRequired();
        builder.HasIndex(entry => entry.Key).IsUnique();
        builder.Property(entry => entry.ModuleKey).HasMaxLength(80).IsRequired();
        builder.HasIndex(entry => new { entry.ModuleKey, entry.Kind });
        builder.Property(entry => entry.Title).HasMaxLength(120).IsRequired();
        builder.Property(entry => entry.Description).HasMaxLength(300).IsRequired().HasDefaultValue(string.Empty);
        builder.Property(entry => entry.Path).HasMaxLength(240);
        builder.Property(entry => entry.ParentKey).HasMaxLength(160);
        builder.Property(entry => entry.Icon).HasMaxLength(80);
        builder.Property(entry => entry.Placement).HasMaxLength(40);
        builder.Property(entry => entry.FeatureFlag).HasMaxLength(120);
        builder.PrimitiveCollection(entry => entry.PermissionKeys).IsRequired();
        builder.PrimitiveCollection(entry => entry.OptionalPermissionKeys).IsRequired();
        builder.PrimitiveCollection(entry => entry.RoleNames).IsRequired();

        builder.Property(entry => entry.CreatedBy).HasMaxLength(128).IsRequired();
        builder.Property(entry => entry.UpdatedBy).HasMaxLength(128);
        builder.Property(entry => entry.RowVersion).IsRowVersion();

        builder.HasData(ModuleCatalogueSeed.Items);
    }
}
