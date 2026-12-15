using LS.Domain.Features.ControlPlane.Modules.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.ControlPlane.EntityConfigurations;

internal sealed class ModuleDefinitionConfiguration : IEntityTypeConfiguration<ModuleDefinition>
{
    public void Configure(EntityTypeBuilder<ModuleDefinition> builder)
    {
        builder.ToTable("ModuleDefinitions");
        builder.HasKey(module => module.Id);

        builder.Property(module => module.Key).HasMaxLength(80).IsRequired();
        builder.HasIndex(module => module.Key).IsUnique();
        builder.Property(module => module.Name).HasMaxLength(120).IsRequired();
        builder.Property(module => module.Description).HasMaxLength(500);
        builder.PrimitiveCollection(module => module.DependencyKeys).IsRequired();
        builder.Ignore(module => module.IsEssential);

        builder.Property(module => module.CreatedBy).HasMaxLength(128).IsRequired();
        builder.Property(module => module.UpdatedBy).HasMaxLength(128);
        // PostgreSQL does not fill a bytea row version, and EF leaves it out of inserts, so the column needs a default.
        builder.Property(module => module.RowVersion).IsRowVersion().HasDefaultValue(Array.Empty<byte>());

        builder.HasData(ModuleDefinitionSeed.Items);
    }
}
