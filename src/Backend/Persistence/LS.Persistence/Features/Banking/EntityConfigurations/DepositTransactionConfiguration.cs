using LS.Domain.Features.Banking.Deposits.Entities;
using LS.Persistence.Features.Banking.Reversals.EntityConfigurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Banking.EntityConfigurations;

internal sealed class DepositTransactionConfiguration : IEntityTypeConfiguration<DepositTransaction>
{
    public void Configure(EntityTypeBuilder<DepositTransaction> builder)
    {
        builder.ToTable("DepositTransactions", "banking");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Amount).HasPrecision(18, 4);
        builder.Property(x => x.BalanceAfter).HasPrecision(18, 4);
        builder.Property(x => x.Reference).HasMaxLength(100);

        // Opening entries are idempotent by reference. Other types (penalties) reuse descriptive references, so only
        // Opening is unique. Enums are stored as strings by the model convention.
        builder.HasIndex(x => new { x.TenantId, x.Type, x.Reference })
            .IsUnique()
            .HasFilter("[Type] = 'Opening' AND [Reference] IS NOT NULL");

        builder.Property(x => x.InterestForfeited).HasPrecision(18, 4);
        builder.HasIndex(x => x.ParentTransactionId);
        builder.HasOneReversal();

        builder.HasOne(x => x.Account)
            .WithMany()
            .HasForeignKey(x => x.DepositAccountId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
