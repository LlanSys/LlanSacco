using LS.Domain.Features.Loans.Reversals.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Loans.Reversals.EntityConfigurations;

internal sealed class LoanReversalConfiguration : IEntityTypeConfiguration<LoanReversal>
{
    public void Configure(EntityTypeBuilder<LoanReversal> builder)
    {
        builder.ToTable("LoanReversals", "loans");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.JournalReference).HasMaxLength(100);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.GuaranteeShortfall).HasPrecision(18, 2);
        builder.Property(x => x.PostedBy).HasMaxLength(200);
        builder.Property(x => x.Reason).HasMaxLength(350);
        builder.Property(x => x.RequestedInCheckoffBy).HasMaxLength(200);
        builder.Ignore(x => x.RequestedBy);
        builder.Property(x => x.DecidedBy).HasMaxLength(200);
        builder.Property(x => x.DecisionReason).HasMaxLength(500);

        // One live request per transaction, so it cannot be reversed twice. By journal, because a loan can be paid out again.
        builder.HasIndex(x => new { x.TenantId, x.JournalReference })
            .IsUnique()
            .HasFilter("\"Status\" IN ('Pending', 'WaitingForBanking', 'Approved')");

        builder.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAt });
    }
}
