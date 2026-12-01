using LS.Domain.Features.Cutover.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Cutover.EntityConfigurations;

internal sealed class OpeningBalanceRowConfiguration : IEntityTypeConfiguration<OpeningBalanceRow>
{
    public void Configure(EntityTypeBuilder<OpeningBalanceRow> builder)
    {
        builder.ToTable("OpeningBalanceRows", "cutover");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.SourceRowId).IsRequired().HasMaxLength(100);
        builder.Property(x => x.MemberNumber).HasMaxLength(50);
        builder.Property(x => x.ProductCode).HasMaxLength(50);
        builder.Property(x => x.AccountCode).HasMaxLength(50);
        builder.Property(x => x.LoanNumber).HasMaxLength(50);
        builder.Property(x => x.ExceptionReason).HasMaxLength(500);

        foreach (var amount in new[]
                 {
                     nameof(OpeningBalanceRow.Amount), nameof(OpeningBalanceRow.AccruedInterest), nameof(OpeningBalanceRow.OriginalPrincipal),
                     nameof(OpeningBalanceRow.InterestArrears), nameof(OpeningBalanceRow.Debit), nameof(OpeningBalanceRow.Credit)
                 })
        {
            builder.Property<decimal?>(amount).HasPrecision(18, 2);
        }

        builder.Property(x => x.InterestRate).HasPrecision(9, 4);

        // A source row is loaded at most once per batch; posting keys its effects on the row.
        builder.HasIndex(x => new { x.BatchId, x.SourceRowId }).IsUnique();
        builder.HasIndex(x => new { x.BatchId, x.Status });
    }
}
