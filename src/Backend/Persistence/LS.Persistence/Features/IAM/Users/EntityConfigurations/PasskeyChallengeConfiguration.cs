using LS.Domain.Features.IAM.Users.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.IAM.Users.EntityConfigurations;

internal sealed class PasskeyChallengeConfiguration : IEntityTypeConfiguration<PasskeyChallenge>
{
    public void Configure(EntityTypeBuilder<PasskeyChallenge> builder)
    {
        builder.ToTable("PasskeyChallenges");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Key)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(x => x.OptionsJson)
            .IsRequired();

        builder.Property(x => x.DeletedBy)
            .HasMaxLength(100);

        // One unspent challenge per key; a spent one with the same key may remain until it is purged.
        builder.HasIndex(x => new { x.TenantId, x.Key }).IsUnique().HasFilter("\"IsDeleted\" = FALSE");
        builder.HasIndex(x => new { x.TenantId, x.ExpiresAtUtc });
    }
}
