using LS.Domain.Features.CheckOff.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.CheckOff.EntityConfigurations;

internal sealed class EmployerPaymentConfiguration : IEntityTypeConfiguration<EmployerPayment>
{
    public void Configure(EntityTypeBuilder<EmployerPayment> builder)
    {
        builder.ToTable("EmployerPayments", "checkoff");
        builder.Property(e => e.Amount).HasPrecision(18, 2);
        builder.Property(e => e.Reference).HasMaxLength(100);

        // A reversed payment gives its reference back.
        builder.HasIndex(e => new { e.TenantId, e.EmployerId, e.Reference }).IsUnique().HasFilter("\"ReversedAt\" IS NULL");

        builder.HasOne(e => e.Employer)
            .WithMany()
            .HasForeignKey(e => e.EmployerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
