using LS.Domain.Features.CheckOff.Entities;
using LS.Persistence.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.CheckOff.EntityConfigurations;

internal sealed class CheckoffBatchConfiguration : IEntityTypeConfiguration<CheckoffBatch>
{
    public void Configure(EntityTypeBuilder<CheckoffBatch> builder)
    {


        builder.ToTable("CheckoffBatches", "checkoff");

        builder.Property(e => e.TotalAmountReceived)
            .HasPrecision(18, 4);

        builder.Property(e => e.Status)
            .HasConversion<string>()
            .HasMaxLength(50);

        builder.Property(e => e.ValidatedBy).HasMaxLength(200);
        builder.Property(e => e.PostedBy).HasMaxLength(200);

        // An employer's file cannot be uploaded twice under one reference, unless the first is cancelled.
        builder.HasIndex(e => new { e.TenantId, e.EmployerId, e.BatchReference })
            .IsUnique()
            .HasFilter("\"Status\" <> 'Cancelled'");

        builder.HasOne(e => e.Employer)
            .WithMany()
            .HasForeignKey(e => e.EmployerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
