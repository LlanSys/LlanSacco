using LS.Domain.Features.Accounting.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Accounting.EntityConfigurations;

internal sealed class ApproverCeilingConfiguration : IEntityTypeConfiguration<ApproverCeiling>
{
    public void Configure(EntityTypeBuilder<ApproverCeiling> builder)
    {
        builder.ToTable("ApproverCeilings", "accounting");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.UserId).HasMaxLength(200);
        builder.Property(x => x.MaxAmount).HasPrecision(18, 4);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Property(x => x.RevokedBy).HasMaxLength(200);

        // One ceiling in effect per approver.
        builder.HasIndex(x => new { x.TenantId, x.UserId }).IsUnique().HasFilter("\"RevokedAt\" IS NULL");
    }
}
