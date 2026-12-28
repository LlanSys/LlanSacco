using LS.Domain.Features.CheckOff.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.CheckOff.EntityConfigurations;

internal sealed class CheckoffReversalLineConfiguration : IEntityTypeConfiguration<CheckoffReversalLine>
{
    public void Configure(EntityTypeBuilder<CheckoffReversalLine> builder)
    {
        builder.ToTable("CheckoffReversalLines", "checkoff");
        builder.Property(e => e.Amount).HasPrecision(18, 4);
        builder.Property(e => e.ReversedAmount).HasPrecision(18, 4);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.Problem).HasMaxLength(CheckoffReversalLine.MaxProblemLength);

        builder.HasOne(e => e.Reversal).WithMany(e => e.Lines).HasForeignKey(e => e.CheckoffReversalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CheckoffStagingRow>().WithMany().HasForeignKey(e => e.CheckoffStagingRowId).OnDelete(DeleteBehavior.Restrict);

        // One live request per line, so nothing is reversed twice.
        builder.HasIndex(e => new { e.TenantId, e.CheckoffStagingRowId })
            .IsUnique()
            .HasFilter("\"Status\" NOT IN ('Refused', 'Dropped')");
    }
}
