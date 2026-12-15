using LS.Domain.Features.Shared.Branches.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Shared.Branches.EntityConfigurations;

internal sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.ToTable("Branches");
        builder.HasKey(static branch => branch.Id);

        builder.Property(static branch => branch.Code).IsRequired().HasMaxLength(Branch.CodeMaxLength);
        builder.Property(static branch => branch.Name).IsRequired().HasMaxLength(Branch.NameMaxLength);
        builder.Property(static branch => branch.IsHeadOffice).IsRequired();
        builder.Property(static branch => branch.IsActive).IsRequired();
        builder.Property(static branch => branch.CreatedBy).IsRequired().HasMaxLength(100);
        builder.Property(static branch => branch.UpdatedBy).HasMaxLength(100);
        builder.Property(static branch => branch.RowVersion).IsRowVersion().IsRequired();

        builder.HasIndex(static branch => new { branch.TenantId, branch.Code })
            .IsUnique()
            .HasDatabaseName("IX_Branches_TenantId_Code");

        // Exactly one head office per workspace: the setup creates it and the head-office change moves the flag.
        builder.HasIndex(static branch => branch.TenantId)
            .IsUnique()
            .HasFilter("\"IsHeadOffice\"")
            .HasDatabaseName("IX_Branches_TenantId_HeadOffice");
    }
}
