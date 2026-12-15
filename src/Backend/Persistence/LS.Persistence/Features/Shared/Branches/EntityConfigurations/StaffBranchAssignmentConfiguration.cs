using LS.Domain.Features.Shared.Branches.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Shared.Branches.EntityConfigurations;

internal sealed class StaffBranchAssignmentConfiguration : IEntityTypeConfiguration<StaffBranchAssignment>
{
    public void Configure(EntityTypeBuilder<StaffBranchAssignment> builder)
    {
        builder.ToTable("StaffBranchAssignments");
        builder.HasKey(static assignment => assignment.Id);

        builder.Property(static assignment => assignment.UserId).IsRequired().HasMaxLength(StaffBranchAssignment.UserIdMaxLength);
        builder.Property(static assignment => assignment.IsPrimary).IsRequired();
        builder.Property(static assignment => assignment.CreatedBy).IsRequired().HasMaxLength(100);
        builder.Property(static assignment => assignment.UpdatedBy).HasMaxLength(100);
        builder.Property(static assignment => assignment.DeletedBy).HasMaxLength(100);
        builder.Property(static assignment => assignment.RowVersion).IsRowVersion().IsRequired();

        builder.HasOne<Branch>()
            .WithMany()
            .HasForeignKey(static assignment => assignment.BranchId)
            .OnDelete(DeleteBehavior.Restrict);

        // One live assignment per user and branch; removed ones stay as history.
        builder.HasIndex(static assignment => new { assignment.TenantId, assignment.UserId, assignment.BranchId })
            .IsUnique()
            .HasFilter("NOT \"IsDeleted\"")
            .HasDatabaseName("IX_StaffBranchAssignments_User_Branch");

        // At most one primary branch per user.
        builder.HasIndex(static assignment => new { assignment.TenantId, assignment.UserId })
            .IsUnique()
            .HasFilter("\"IsPrimary\" AND NOT \"IsDeleted\"")
            .HasDatabaseName("IX_StaffBranchAssignments_User_Primary");
    }
}
