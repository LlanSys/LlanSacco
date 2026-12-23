using LS.Domain.Features.Banking.FOSA.Entities;
using LS.Persistence.Features.Banking.Reversals.EntityConfigurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Banking.FOSA.EntityConfigurations;

internal sealed class CashMovementConfiguration : IEntityTypeConfiguration<CashMovement>
{
    public void Configure(EntityTypeBuilder<CashMovement> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("CashMovements");

        // The caller chooses the id so a repeat is recognised; it is unique within a tenant only.
        builder.HasKey(movement => new { movement.TenantId, movement.Id });
        builder.Property(movement => movement.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(movement => movement.Amount).HasPrecision(18, 4);
        builder.Property(movement => movement.Reference).HasMaxLength(200).IsRequired();
        builder.HasOneReversal();
        builder.HasOne<TellerTill>().WithMany().HasForeignKey(movement => movement.TellerTillId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Vault>().WithMany().HasForeignKey(movement => movement.VaultId).OnDelete(DeleteBehavior.Restrict);
    }
}
