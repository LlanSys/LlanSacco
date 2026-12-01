using LS.Domain.Features.IAM.PlatformStaff.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.IAM.PlatformStaff.EntityConfigurations;

internal sealed class PlatformStaffChangeConfiguration : IEntityTypeConfiguration<PlatformStaffChange>
{
    public void Configure(EntityTypeBuilder<PlatformStaffChange> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("PlatformStaffChanges");
        builder.HasKey(change => change.Id);
        builder.Property(change => change.UserId).IsRequired().HasMaxLength(450);
        builder.Property(change => change.ActorId).IsRequired().HasMaxLength(450);
        builder.Property(change => change.Action).IsRequired().HasMaxLength(40);
        builder.Property(change => change.Reason).IsRequired().HasMaxLength(500);
        builder.Property(change => change.PreviousPermissionsJson).IsRequired();
        builder.Property(change => change.CurrentPermissionsJson).IsRequired();
        builder.HasIndex(change => new { change.TenantId, change.UserId, change.OccurredAt })
            .HasDatabaseName("IX_PlatformStaffChanges_Tenant_User_OccurredAt");
    }
}