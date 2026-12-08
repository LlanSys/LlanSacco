using LS.Domain.Features.Banking.Savings.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Banking.EntityConfigurations;

internal sealed class SavingsInterestRunConfiguration : IEntityTypeConfiguration<SavingsInterestRun>
{
    public void Configure(EntityTypeBuilder<SavingsInterestRun> builder)
    {
        builder.ToTable("SavingsInterestRuns", "banking");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Property(x => x.Rate).HasPrecision(18, 4);
        builder.Property(x => x.WithholdingTaxRate).HasPrecision(18, 4);
        builder.Property(x => x.TotalInterest).HasPrecision(18, 4);
        builder.Property(x => x.TotalTax).HasPrecision(18, 4);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.PreparedBy).HasMaxLength(100);
        builder.Property(x => x.ApprovedBy).HasMaxLength(100);
        builder.Property(x => x.ApprovalReference).HasMaxLength(200);
        builder.HasOne<SavingsProduct>().WithMany().HasForeignKey(x => x.SavingsProductId).OnDelete(DeleteBehavior.Restrict);

        // One live run per product and year, so a year's interest cannot be paid twice.
        builder.HasIndex(x => new { x.TenantId, x.SavingsProductId, x.Year }).IsUnique().HasFilter("\"Status\" <> 'Cancelled'");
    }
}
