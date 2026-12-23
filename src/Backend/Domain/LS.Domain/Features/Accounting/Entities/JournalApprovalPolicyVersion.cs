using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Entities;

namespace LS.Domain.Features.Accounting.Entities;

/// <summary>
/// Who must approve a journal entered by staff, by its total. A version is never edited: a change adds the next one, which
/// applies at once to journals submitted from then on. Journals already submitted keep the version they were submitted under.
/// </summary>
public class JournalApprovalPolicyVersion : BaseEntity, IRetainedFinancialRecord
{
    public const int MaxBands = 10;
    public const int MaxApprovals = 5;

    public int Version { get; set; }

    public DateTimeOffset EffectiveFrom { get; set; }

    public required string Reason { get; set; }

    /// <summary>When set, an approver must belong to the journal's branch, or to the head office.</summary>
    public bool BranchScoped { get; set; }

    public ICollection<JournalApprovalBand> Bands { get; set; } = [];

    /// <summary>The most a personal ceiling may cover: the limit of the highest band below the top one. Null when there is only one band.</summary>
    public decimal? CeilingLimit => Bands.Max(band => band.UpTo);

    /// <summary>What every workspace starts with, until it sets its own.</summary>
    public static JournalApprovalPolicyVersion CreateDefault(Guid tenantId, DateTimeOffset now, string createdBy) =>
        Create(tenantId, 1, now, "Starting policy", branchScoped: false, [(100_000m, 1, 0), (500_000m, 1, 1), (null, 2, 1)], createdBy);

    public static JournalApprovalPolicyVersion Create(
        Guid tenantId,
        int version,
        DateTimeOffset effectiveFrom,
        string reason,
        bool branchScoped,
        IReadOnlyList<(decimal? UpTo, int Approvals, int SeniorApprovals)> bands,
        string createdBy)
    {
        if (FindProblem(bands) is { } problem)
        {
            throw new ArgumentException(problem, nameof(bands));
        }

        var policy = new JournalApprovalPolicyVersion
        {
            TenantId = tenantId,
            Version = version,
            EffectiveFrom = effectiveFrom,
            Reason = reason,
            BranchScoped = branchScoped,
            CreatedBy = createdBy
        };

        policy.Bands =
        [
            .. bands.Select(band => new JournalApprovalBand
            {
                TenantId = tenantId,
                PolicyVersionId = policy.Id,
                UpTo = band.UpTo,
                RequiredApprovals = band.Approvals,
                RequiredSeniorApprovals = band.SeniorApprovals,
                CreatedBy = createdBy
            })
        ];

        return policy;
    }

    /// <summary>
    /// Why these bands cannot be used, or null. Each band starts where the one before it ends, so rising limits with an
    /// unlimited top band leave no gap and no overlap.
    /// </summary>
    public static string? FindProblem(IReadOnlyList<(decimal? UpTo, int Approvals, int SeniorApprovals)> bands)
    {
        ArgumentNullException.ThrowIfNull(bands);

        if (bands.Count is 0 or > MaxBands)
        {
            return $"Set between 1 and {MaxBands} bands.";
        }

        if (bands[^1].UpTo is not null)
        {
            return "The last band must have no upper limit, so that every amount is covered.";
        }

        var previous = 0m;

        foreach (var (upTo, approvals, seniorApprovals) in bands)
        {
            if (approvals is < 1 or > MaxApprovals)
            {
                return $"Each band needs between 1 and {MaxApprovals} approvals.";
            }

            if (seniorApprovals < 0 || seniorApprovals > approvals)
            {
                return "A band cannot need more senior approvals than approvals.";
            }

            if (upTo is not { } limit)
            {
                continue;
            }

            if (limit <= previous)
            {
                return "Each band's upper limit must be above the limit of the band before it.";
            }

            if (decimal.Round(limit, 2) != limit)
            {
                return "Band limits can have at most two decimal places.";
            }

            previous = limit;
        }

        return bands.Count(band => band.UpTo is null) == 1 ? null : "Only the last band can have no upper limit.";
    }

    /// <summary>The band a total falls in. A total equal to a band's limit is still in that band.</summary>
    public JournalApprovalBand BandFor(decimal amount) =>
        Bands.OrderBy(band => band.UpTo ?? decimal.MaxValue).First(band => band.UpTo is null || amount <= band.UpTo);
}
