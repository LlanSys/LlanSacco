using LS.Domain.Features.Loans.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Loans.EntityConfigurations;

internal sealed class LoanRepaymentAllocationConfiguration : IEntityTypeConfiguration<LoanRepaymentAllocation>
{
    public void Configure(EntityTypeBuilder<LoanRepaymentAllocation> builder)
    {
        builder.ToTable("LoanRepaymentAllocations", "loans");

        builder.Property(x => x.Interest).HasPrecision(18, 2);
        builder.Property(x => x.Principal).HasPrecision(18, 2);

        builder.HasIndex(x => x.LoanRepaymentId);
        builder.HasIndex(x => x.LoanRepaymentScheduleId);

        builder.HasOne<LoanRepayment>().WithMany().HasForeignKey(x => x.LoanRepaymentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LoanRepaymentSchedule>().WithMany().HasForeignKey(x => x.LoanRepaymentScheduleId).OnDelete(DeleteBehavior.Restrict);
    }
}
