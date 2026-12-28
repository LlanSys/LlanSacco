using LS.Domain.Features.CheckOff.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.CheckOff.EntityConfigurations;

internal sealed class CheckoffReversalConfiguration : IEntityTypeConfiguration<CheckoffReversal>
{
    public void Configure(EntityTypeBuilder<CheckoffReversal> builder)
    {
        builder.ToTable("CheckoffReversals", "checkoff");
        builder.Property(e => e.Amount).HasPrecision(18, 4);
        builder.Property(e => e.Reason).HasMaxLength(350);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.DecidedBy).HasMaxLength(200);
        builder.Property(e => e.DecisionReason).HasMaxLength(500);

        builder.HasOne<Employer>().WithMany().HasForeignKey(e => e.EmployerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CheckoffBatch>().WithMany().HasForeignKey(e => e.CheckoffBatchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EmployerPayment>().WithMany().HasForeignKey(e => e.EmployerPaymentId).OnDelete(DeleteBehavior.Restrict);

        // One live request per payment, so it cannot be reversed twice.
        builder.HasIndex(e => new { e.TenantId, e.EmployerPaymentId })
            .IsUnique()
            .HasFilter("\"EmployerPaymentId\" IS NOT NULL AND \"Status\" IN ('Pending', 'Completed')");

        builder.HasIndex(e => new { e.TenantId, e.Status, e.CreatedAt });
    }
}
