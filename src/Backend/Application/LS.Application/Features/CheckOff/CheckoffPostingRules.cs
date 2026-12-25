using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;
using System.Linq.Expressions;

namespace LS.Application.Features.CheckOff;

internal static class CheckoffPostingRules
{
    /// <summary>Longer than the automatic attempts take, so by then nothing is posting the batch any more.</summary>
    private static readonly TimeSpan GivenUpAfter = TimeSpan.FromMinutes(10);

    /// <summary>A line that was refused. It waits to be posted again or left out.</summary>
    public static Expression<Func<CheckoffStagingRow, bool>> IsRefused(Guid tenantId, Guid batchId) =>
        row => row.TenantId == tenantId && row.CheckoffBatchId == batchId
            && row.Status == CheckoffRowStatus.Validated && row.ExceptionReason != null;

    public static bool CanRetry(CheckoffBatch batch, bool hasRefusedLines, DateTimeOffset now) =>
        batch.Status == CheckoffBatchStatus.Posting
        && (hasRefusedLines || batch.PostingStartedAt is null || now - batch.PostingStartedAt > GivenUpAfter);
}
