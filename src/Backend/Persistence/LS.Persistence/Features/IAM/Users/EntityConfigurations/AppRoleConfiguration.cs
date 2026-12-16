using LS.Domain.Features.IAM.Users.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.IAM.Users.EntityConfigurations;

internal sealed class AppRoleConfiguration : IEntityTypeConfiguration<AppRole>
{
    public void Configure(EntityTypeBuilder<AppRole> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("AspNetRoles");

        builder.Property(role => role.DepartmentId);

        // Role names are unique within a tenant, not across the platform (StarterTemplate parity).
        builder.Property(role => role.TenantId).IsRequired();
        builder.HasIndex(role => role.NormalizedName).IsUnique(false).HasDatabaseName("IX_Roles_NormalizedName");
        builder.HasIndex(role => new { role.TenantId, role.NormalizedName }).IsUnique().HasDatabaseName("UX_Roles_Tenant_Name");

        builder.Property(role => role.ModuleKey).HasMaxLength(80);
        builder.Property(role => role.TemplateKey).HasMaxLength(160);
        builder.PrimitiveCollection(role => role.PendingOptionalPermissionKeys).IsRequired();

        builder.Property(role => role.DeletedBy)
            .HasMaxLength(100);

        builder.HasIndex(role => role.IsDeleted)
            .HasDatabaseName("IX_AspNetRoles_IsDeleted");

        builder.HasIndex(role => role.DepartmentId)
            .HasDatabaseName("IX_AspNetRoles_DepartmentId");
    }
}
