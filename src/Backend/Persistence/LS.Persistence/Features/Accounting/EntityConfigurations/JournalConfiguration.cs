using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Features.Accounting.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Accounting.EntityConfigurations;

internal sealed class JournalConfiguration : IEntityTypeConfiguration<Journal>
{
    public void Configure(EntityTypeBuilder<Journal> builder)
    {
        ArgumentNullException.ThrowIfNull(builder, nameof(builder));
        builder.ToTable("Journals", "accounting");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.ReferenceNumber).IsRequired().HasMaxLength(100);
        builder.Property(e => e.Description).IsRequired().HasMaxLength(500);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(e => e.ReviewedBy).HasMaxLength(200);
        builder.Property(e => e.RejectionReason).HasMaxLength(500);
        builder.Property(e => e.WithdrawalReason).HasMaxLength(500);
        builder.Property(e => e.SourceModule).HasMaxLength(50);
        // Existing journals are operational; the column default covers rows written before the kind existed.
        builder.Property(e => e.Kind).HasConversion<string>().HasMaxLength(20).HasDefaultValue(JournalKind.Operational).HasSentinel((JournalKind)0);

        // At most one opening journal per cutover batch.
        builder.HasIndex(e => new { e.TenantId, e.SourceBatchId }).IsUnique().HasFilter("\"SourceBatchId\" IS NOT NULL");

        builder.HasIndex(e => new { e.TenantId, e.ReferenceNumber }).IsUnique();

        // The approval queue reads journals awaiting approval; the register reads posted ones by date.
        builder.HasIndex(e => new { e.TenantId, e.Status, e.TransactionDate });

        // A rejected or withdrawn journal is corrected at most once; a correction that is refused in turn is itself corrected.
        builder.HasIndex(e => new { e.TenantId, e.SupersedesJournalId }).IsUnique().HasFilter("\"SupersedesJournalId\" IS NOT NULL");
        builder.HasOne<Journal>()
            .WithMany()
            .HasForeignKey(e => e.SupersedesJournalId)
            .OnDelete(DeleteBehavior.Restrict);

        // A journal has at most one reversal pending or posted. A refused reversal leaves room for another.
        builder.HasIndex(e => new { e.TenantId, e.ReversalOfJournalId })
            .IsUnique()
            .HasFilter("\"ReversalOfJournalId\" IS NOT NULL AND \"Status\" NOT IN ('Rejected', 'Withdrawn')");

        builder.HasOne<Journal>()
            .WithMany()
            .HasForeignKey(e => e.ReversalOfJournalId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasData(LS.Persistence.Features.Accounting.Seeds.ChartOfAccountsSeed.Journals);

        builder.HasMany(e => e.Lines)
            .WithOne(e => e.Journal)
            .HasForeignKey(e => e.JournalId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(e => e.Approvals)
            .WithOne()
            .HasForeignKey(e => e.JournalId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<JournalApprovalPolicyVersion>()
            .WithMany()
            .HasForeignKey(e => e.ApprovalPolicyVersionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
