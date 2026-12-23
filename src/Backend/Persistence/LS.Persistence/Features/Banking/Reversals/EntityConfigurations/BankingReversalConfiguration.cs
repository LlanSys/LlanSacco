using LS.Domain.Features.Banking.Reversals.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Banking.Reversals.EntityConfigurations;

internal sealed class BankingReversalConfiguration : IEntityTypeConfiguration<BankingReversal>
{
    public void Configure(EntityTypeBuilder<BankingReversal> builder)
    {
        builder.ToTable("BankingReversals", "banking");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.JournalReference).HasMaxLength(100);
        builder.Property(x => x.Amount).HasPrecision(18, 4);
        builder.Property(x => x.PostedBy).HasMaxLength(100);
        builder.Property(x => x.Reason).HasMaxLength(350);
        builder.Property(x => x.DecidedBy).HasMaxLength(100);
        builder.Property(x => x.DecisionReason).HasMaxLength(500);

        // One live request per transaction, so it cannot be reversed twice.
        builder.HasIndex(x => new { x.TenantId, x.TransactionId }).IsUnique().HasFilter("\"Status\" IN ('Pending', 'Approved')");
        builder.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAt });
    }
}
