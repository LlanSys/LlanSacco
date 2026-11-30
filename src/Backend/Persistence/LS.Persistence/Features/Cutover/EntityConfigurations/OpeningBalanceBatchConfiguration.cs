using LS.Domain.Features.Cutover.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Cutover.EntityConfigurations;

internal sealed class OpeningBalanceBatchConfiguration : IEntityTypeConfiguration<OpeningBalanceBatch>
{
    public void Configure(EntityTypeBuilder<OpeningBalanceBatch> builder)
    {
        builder.ToTable("OpeningBalanceBatches", "cutover");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.MappingVersion).IsRequired().HasMaxLength(50);
        builder.Property(x => x.Description).HasMaxLength(250);
        builder.Property(x => x.PreparedBy).IsRequired().HasMaxLength(200);
        builder.Property(x => x.ApprovedBy).HasMaxLength(200);
        builder.Property(x => x.RejectedBy).HasMaxLength(200);
        builder.Property(x => x.RejectionReason).HasMaxLength(500);
        builder.Property(x => x.ContentHash).HasMaxLength(64);

        builder.HasMany(x => x.Rows)
            .WithOne(x => x.Batch)
            .HasForeignKey(x => x.BatchId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.TenantId, x.Cutoff, x.Status });
    }
}
