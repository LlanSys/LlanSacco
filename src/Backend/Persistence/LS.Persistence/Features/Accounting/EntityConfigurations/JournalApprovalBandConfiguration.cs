using LS.Domain.Features.Accounting.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Accounting.EntityConfigurations;

internal sealed class JournalApprovalBandConfiguration : IEntityTypeConfiguration<JournalApprovalBand>
{
    public void Configure(EntityTypeBuilder<JournalApprovalBand> builder)
    {
        builder.ToTable("JournalApprovalBands", "accounting");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.UpTo).HasPrecision(18, 4);
    }
}
