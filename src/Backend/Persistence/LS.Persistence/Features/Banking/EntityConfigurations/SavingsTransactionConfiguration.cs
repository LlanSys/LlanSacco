using LS.Domain.Features.Banking.Savings.Entities;
using LS.Persistence.Features.Banking.Reversals.EntityConfigurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Banking.EntityConfigurations;

internal sealed class SavingsTransactionConfiguration : IEntityTypeConfiguration<SavingsTransaction>
{
    public void Configure(EntityTypeBuilder<SavingsTransaction> builder)
    {
        builder.HasIndex(x => new { x.TenantId, x.GuarantorOperationId, x.GuarantorPledgeId });
        builder.ToTable("SavingsTransactions", "banking");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Amount).HasPrecision(18, 4);
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(50);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.ExternalReferenceId).HasMaxLength(100);

        builder.HasIndex(x => x.SavingsAccountId);
        builder.HasIndex(x => new { x.TenantId, x.Type, x.ExternalReferenceId }).IsUnique().HasFilter("\"ExternalReferenceId\" IS NOT NULL AND \"ReversedAt\" IS NULL"); // a payment counts once, but its reference is free again after a reversal
        builder.HasIndex(x => x.ParentTransactionId);
        builder.HasOneReversal();
    }
}
