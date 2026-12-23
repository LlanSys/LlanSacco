using LS.Domain.Features.Accounting.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Accounting.EntityConfigurations;

internal sealed class JournalApprovalConfiguration : IEntityTypeConfiguration<JournalApproval>
{
    public void Configure(EntityTypeBuilder<JournalApproval> builder)
    {
        builder.ToTable("JournalApprovals", "accounting");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ApproverId).HasMaxLength(200);

        // Nobody approves the same journal twice.
        builder.HasIndex(x => new { x.JournalId, x.ApproverId }).IsUnique();
    }
}
