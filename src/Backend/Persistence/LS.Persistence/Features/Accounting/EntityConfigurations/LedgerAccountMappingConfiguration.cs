using LS.Domain.Features.Accounting.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Accounting.EntityConfigurations;

internal sealed class LedgerAccountMappingConfiguration : IEntityTypeConfiguration<LedgerAccountMapping>
{
    public void Configure(EntityTypeBuilder<LedgerAccountMapping> builder)
    {
        builder.ToTable("LedgerAccountMappings", "accounting");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Subject).IsRequired().HasMaxLength(50);
        builder.Property(x => x.Description).HasMaxLength(250);

        builder.HasOne(x => x.ControlAccount)
            .WithMany()
            .HasForeignKey(x => x.ControlGlAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.InterestAccount)
            .WithMany()
            .HasForeignKey(x => x.InterestGlAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        // One mapping per subject; tenant-wide subjects use an empty SubjectId so the index still applies.
        builder.HasIndex(x => new { x.TenantId, x.Subject, x.SubjectId }).IsUnique();
    }
}
