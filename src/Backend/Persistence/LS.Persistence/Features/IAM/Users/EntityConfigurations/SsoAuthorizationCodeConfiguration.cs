using LS.Domain.Features.IAM.Users.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.IAM.Users.EntityConfigurations;

internal sealed class SsoAuthorizationCodeConfiguration : IEntityTypeConfiguration<SsoAuthorizationCode>
{
    public void Configure(EntityTypeBuilder<SsoAuthorizationCode> builder)
    {
        builder.ToTable("SsoAuthorizationCodes");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Hash)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(x => x.UserId)
            .IsRequired()
            .HasMaxLength(450);

        builder.Property(x => x.SecurityStampHash)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(x => x.ConnectionProvider)
            .HasMaxLength(32);

        builder.Property(x => x.DeletedBy)
            .HasMaxLength(100);

        builder.HasIndex(x => x.Hash).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.ExpiresAt });
    }
}
