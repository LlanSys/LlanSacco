using LS.Domain.Features.Banking.Savings.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Banking.EntityConfigurations;

internal sealed class SavingsInterestAllocationConfiguration : IEntityTypeConfiguration<SavingsInterestAllocation>
{
    public void Configure(EntityTypeBuilder<SavingsInterestAllocation> builder)
    {
        builder.ToTable("SavingsInterestAllocations", "banking");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Property(x => x.AverageBalance).HasPrecision(18, 4);
        builder.Property(x => x.Interest).HasPrecision(18, 4);
        builder.Property(x => x.WithholdingTax).HasPrecision(18, 4);
        builder.HasOne<SavingsInterestRun>().WithMany().HasForeignKey(x => x.SavingsInterestRunId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SavingsAccount>().WithMany().HasForeignKey(x => x.SavingsAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.SavingsInterestRunId, x.SavingsAccountId }).IsUnique();
    }
}
