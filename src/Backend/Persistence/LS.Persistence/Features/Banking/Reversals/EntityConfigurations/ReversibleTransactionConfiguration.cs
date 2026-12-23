using LS.Domain.Features.Banking.Reversals;
using LS.Domain.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LS.Persistence.Features.Banking.Reversals.EntityConfigurations;

internal static class ReversibleTransactionConfiguration
{
    /// <summary>A transaction is cancelled at most once.</summary>
    public static void HasOneReversal<T>(this EntityTypeBuilder<T> builder) where T : BaseEntity, IReversibleTransaction =>
        builder.HasIndex(x => new { x.TenantId, x.ReversalOfId }).IsUnique().HasFilter("\"ReversalOfId\" IS NOT NULL");
}
