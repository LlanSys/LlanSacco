using LS.Application.Features.Accounting.Queries;
using LS.Application.Features.ControlPlane.Modules;
using LS.Domain.Features.Accounting.Entities;

namespace LS.Tests.Unit.Features.Accounting;

public class JournalApprovalPolicyTests
{
    private static readonly JournalApprovalPolicyVersion Default = JournalApprovalPolicyVersion.CreateDefault(Guid.CreateVersion7(), default, "System");

    public static TheoryData<string, (decimal?, int, int)[]> UnusableBands => new()
    {
        { "no bands", [] },
        { "nothing covers the largest amounts", [(100m, 1, 0)] },
        { "an unlimited band below the top", [(null, 1, 0), (null, 2, 1)] },
        { "limits that fall", [(500m, 1, 0), (100m, 1, 0), (null, 1, 0)] },
        { "the same limit twice", [(100m, 1, 0), (100m, 2, 0), (null, 2, 0)] },
        { "a limit of zero", [(0m, 1, 0), (null, 1, 0)] },
        { "more senior approvals than approvals", [(null, 1, 2)] },
        { "negative senior approvals", [(null, 1, -1)] },
        { "no approval at all", [(null, 0, 0)] },
        { "more approvals than allowed", [(null, 6, 0)] },
        { "a third decimal place", [(100.005m, 1, 0), (null, 1, 0)] },
        { "too many bands", [.. Enumerable.Range(1, 10).Select(limit => ((decimal?)limit, 1, 0)), (null, 1, 0)] },
    };

    [Theory]
    [MemberData(nameof(UnusableBands))]
    public void Unusable_bands_are_refused(string reason, (decimal?, int, int)[] bands)
    {
        Assert.True(JournalApprovalPolicyVersion.FindProblem(bands) is not null, reason);
        Assert.Throws<ArgumentException>(() => JournalApprovalPolicyVersion.Create(Guid.Empty, 1, default, "Test", false, bands, "tester"));
    }

    [Theory]
    [InlineData("0.01", 1, 0)]
    [InlineData("100000", 1, 0)]
    [InlineData("100000.01", 1, 1)]
    [InlineData("500000", 1, 1)]
    [InlineData("500000.01", 2, 1)]
    [InlineData("99999999999", 2, 1)]
    public void A_total_equal_to_a_limit_is_still_in_that_band(string amount, int approvals, int senior)
    {
        var band = Default.BandFor(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal((approvals, senior), (band.RequiredApprovals, band.RequiredSeniorApprovals));
    }

    [Fact]
    public void Ceilings_stop_below_the_top_band()
    {
        Assert.Equal(500_000m, Default.CeilingLimit);
        Assert.Null(JournalApprovalPolicyVersion.Create(Guid.Empty, 1, default, "Test", false, [(null, 1, 1)], "tester").CeilingLimit);
    }

    [Fact]
    public void Bands_too_few_people_can_approve_are_reported()
    {
        Assert.Empty(Warnings(new() { ["a"] = Senior, ["b"] = Standard }));

        Assert.Equal(
            [
                "Journals above KES 100,000 and up to KES 500,000 need 1 senior approvals, but nobody can give one for all of them.",
                "Journals above KES 500,000 need 2 approvals, but only 1 person can approve journals.",
                "Journals above KES 500,000 need 1 senior approvals, but nobody can give one for all of them."
            ],
            Warnings(new() { ["a"] = Standard }));

        // A ceiling covers the middle band only when it reaches its limit, and never the top one.
        Assert.Equal(2, Warnings(new() { ["a"] = Standard, ["b"] = Standard }, new() { ["a"] = 499_999m }).Length);
        Assert.Contains("above KES 500,000", Assert.Single(Warnings(new() { ["a"] = Standard, ["b"] = Standard }, new() { ["a"] = 500_000m })), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("transactions.create", false)]
    [InlineData("transactions.reverse", false)]
    [InlineData("transactions.approve.senior", true)]
    public void Whoever_sets_the_policy_may_approve_journals_but_not_prepare_them(string other, bool allowed) =>
        Assert.Equal(allowed, !SeparatedDuties.FindConflicts(["journal-approval-policy.manage", other]).Any());

    private static readonly HashSet<string> Standard = ["transactions.approve"];
    private static readonly HashSet<string> Senior = ["transactions.approve.senior"];

    private static string[] Warnings(Dictionary<string, IReadOnlySet<string>> approvers, Dictionary<string, decimal>? ceilings = null) =>
        [.. GetJournalApprovalPolicyQueryHandler.FindWarnings(Default, approvers, ceilings ?? [])];
}
