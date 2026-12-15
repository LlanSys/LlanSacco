using LS.Domain.Features.Shared.Branches.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Shared.Branches.EntityConfigurations;

internal sealed class StaffBranchAssignmentChangeConfiguration : IEntityTypeConfiguration<StaffBranchAssignmentChange>
{
    public void Configure(EntityTypeBuilder<StaffBranchAssignmentChange> builder)
    {
        builder.ToTable("StaffBranchAssignmentChanges");
        builder.HasKey(static change => change.Id);

        builder.Property(static change => change.UserId).IsRequired().HasMaxLength(StaffBranchAssignment.UserIdMaxLength);
        builder.Property(static change => change.Kind).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(static change => change.ChangedBy).IsRequired().HasMaxLength(100);
        builder.Property(static change => change.ChangedAt).IsRequired();
        builder.Property(static change => change.CreatedBy).IsRequired().HasMaxLength(100);
        builder.Property(static change => change.UpdatedBy).HasMaxLength(100);
        builder.Property(static change => change.RowVersion).IsRowVersion().IsRequired();

        builder.HasOne<Branch>()
            .WithMany()
            .HasForeignKey(static change => change.BranchId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(static change => new { change.TenantId, change.UserId, change.ChangedAt })
            .HasDatabaseName("IX_StaffBranchAssignmentChanges_User");
    }
}
