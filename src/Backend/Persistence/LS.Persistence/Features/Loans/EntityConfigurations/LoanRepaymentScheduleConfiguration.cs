using LS.Domain.Features.Loans.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Loans.EntityConfigurations;

internal sealed class LoanRepaymentScheduleConfiguration : IEntityTypeConfiguration<LoanRepaymentSchedule>
{
    public void Configure(EntityTypeBuilder<LoanRepaymentSchedule> builder)
    {
        builder.ToTable("LoanRepaymentSchedules");

        builder.Property(x => x.PrincipalExpected)
            .HasPrecision(18, 2);

        builder.Property(x => x.InterestExpected)
            .HasPrecision(18, 2);

        builder.Property(x => x.InterestCharged)
            .HasPrecision(18, 2);

        builder.Property(x => x.PrincipalDue)
            .HasPrecision(18, 2);

        builder.Property(x => x.InterestPaid)
            .HasPrecision(18, 2);

        builder.Property(x => x.PrincipalPaid)
            .HasPrecision(18, 2);

        // Two people charging at once must not add the same month twice.
        builder.HasIndex(x => new { x.LoanApplicationId, x.InstallmentNumber })
            .IsUnique()
            .HasFilter("\"CancelledAt\" IS NULL");

        builder.Ignore(x => x.TotalExpected);
        builder.Ignore(x => x.InterestUnpaid);
        builder.Ignore(x => x.PrincipalUnpaid);
        builder.Ignore(x => x.Unpaid);
    }
}
