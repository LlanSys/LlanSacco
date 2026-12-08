using LS.Domain.Features.Accounting.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Accounting.EntityConfigurations;

internal sealed class LedgerLockConfiguration : IEntityTypeConfiguration<LedgerLock>
{
    public void Configure(EntityTypeBuilder<LedgerLock> builder)
    {
        builder.ToTable("LedgerLocks", "accounting");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.HasIndex(x => new { x.TenantId, x.CreatedAt });
    }
}
