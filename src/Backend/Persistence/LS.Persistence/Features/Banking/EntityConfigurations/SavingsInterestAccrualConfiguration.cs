using LS.Domain.Features.Banking.Savings.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Banking.EntityConfigurations;

internal sealed class SavingsInterestAccrualConfiguration : IEntityTypeConfiguration<SavingsInterestAccrual>
{
    public void Configure(EntityTypeBuilder<SavingsInterestAccrual> builder)
    {
        builder.ToTable("SavingsInterestAccruals", "banking");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Property(x => x.ClosingBalance).HasPrecision(18, 4);
        builder.Property(x => x.Rate).HasPrecision(18, 4);
        builder.Property(x => x.Amount).HasPrecision(18, 4);
        builder.HasOne<SavingsProduct>().WithMany().HasForeignKey(x => x.SavingsProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.TenantId, x.SavingsProductId, x.AccruedOn }).IsUnique();
    }
}
