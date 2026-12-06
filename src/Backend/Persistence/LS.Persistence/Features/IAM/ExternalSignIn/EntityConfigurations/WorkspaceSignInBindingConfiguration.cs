using LS.Domain.Features.IAM.ExternalSignIn.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.IAM.ExternalSignIn.EntityConfigurations;

internal sealed class WorkspaceSignInBindingConfiguration : IEntityTypeConfiguration<WorkspaceSignInBinding>
{
    public void Configure(EntityTypeBuilder<WorkspaceSignInBinding> builder)
    {
        builder.ToTable("WorkspaceSignInBindings");
        builder.HasKey(binding => binding.Id);
        builder.Property(binding => binding.Provider).IsRequired().HasMaxLength(32).IsUnicode(false);
        builder.Property(binding => binding.DirectoryKey).IsRequired().HasMaxLength(253).IsUnicode(false);
        builder.Property(binding => binding.DirectoryLabel).IsRequired().HasMaxLength(253);
        builder.Property(binding => binding.BoundByUserId).IsRequired().HasMaxLength(450);
        builder.Property(binding => binding.DeletedBy).HasMaxLength(450);
        builder.Property(binding => binding.ReleaseReason).HasMaxLength(500);

        // One active binding per provider and directory across every workspace in the database.
        builder.HasIndex(binding => new { binding.Provider, binding.DirectoryKey })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");

        builder.HasIndex(binding => binding.TenantId);
    }
}
