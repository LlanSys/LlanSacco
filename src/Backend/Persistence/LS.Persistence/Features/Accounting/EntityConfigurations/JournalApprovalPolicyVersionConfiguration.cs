using LS.Domain.Features.Accounting.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Accounting.EntityConfigurations;

internal sealed class JournalApprovalPolicyVersionConfiguration : IEntityTypeConfiguration<JournalApprovalPolicyVersion>
{
    public void Configure(EntityTypeBuilder<JournalApprovalPolicyVersion> builder)
    {
        builder.ToTable("JournalApprovalPolicyVersions", "accounting");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Ignore(x => x.CeilingLimit);

        // Two people saving a change at once cannot both add the next version.
        builder.HasIndex(x => new { x.TenantId, x.Version }).IsUnique();
        builder.HasMany(x => x.Bands)
            .WithOne()
            .HasForeignKey(x => x.PolicyVersionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
