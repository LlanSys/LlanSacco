using LS.Domain.Features.Banking.Dividends.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Banking.EntityConfigurations;

internal sealed class ReserveTransferConfiguration : IEntityTypeConfiguration<ReserveTransfer>
{
    public void Configure(EntityTypeBuilder<ReserveTransfer> builder)
    {
        builder.ToTable("ReserveTransfers", "banking");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Property(x => x.Amount).HasPrecision(18, 4);
        builder.Ignore(x => x.JournalReference);

        // Two people recording the same transfer at once conflict instead of moving the money twice.
        builder.HasIndex(x => new { x.TenantId, x.Year, x.Number }).IsUnique();
    }
}
