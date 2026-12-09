using LS.Domain.Features.Banking.Dividends.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Banking.EntityConfigurations;

internal sealed class DividendAllocationConfiguration : IEntityTypeConfiguration<DividendAllocation>
{
    public void Configure(EntityTypeBuilder<DividendAllocation> builder)
    {
        builder.ToTable("DividendAllocations", "banking");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Property(x => x.AverageShares).HasPrecision(18, 4);
        builder.Property(x => x.Dividend).HasPrecision(18, 4);
        builder.Property(x => x.WithholdingTax).HasPrecision(18, 4);
        builder.HasOne<DividendRun>().WithMany().HasForeignKey(x => x.DividendRunId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.DividendRunId, x.MemberId }).IsUnique();
    }
}
