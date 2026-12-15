using LS.Domain.Features.IAM.Menus.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.IAM.Menus.EntityConfigurations;

internal sealed class NavigationOverrideConfiguration : IEntityTypeConfiguration<NavigationOverride>
{
    public void Configure(EntityTypeBuilder<NavigationOverride> builder)
    {
        builder.ToTable("NavigationOverrides");
        builder.HasKey(row => row.Id);

        // A removed override must not stop the workspace from adding one for the same page again.
        builder.HasIndex(row => new { row.TenantId, row.PageKey })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");

        builder.Property(row => row.PageKey).HasMaxLength(160).IsRequired();
        builder.Property(row => row.Title).HasMaxLength(120).IsRequired();
        builder.Property(row => row.Icon).HasMaxLength(80);
        builder.Property(row => row.Placement).HasMaxLength(40);
        builder.PrimitiveCollection(row => row.RoleNames).IsRequired();
        builder.PrimitiveCollection(row => row.PermissionKeys).IsRequired();

        builder.Property(row => row.CreatedBy).HasMaxLength(120).IsRequired();
        builder.Property(row => row.UpdatedBy).HasMaxLength(120);
        builder.Property(row => row.DeletedBy).HasMaxLength(120);
    }
}
