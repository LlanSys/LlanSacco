using LS.Application.Features.Accounting.Contracts;
using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Application.Features.Loans.Contracts.Interfaces;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;

namespace LS.Application.Features.CheckOff.Services;

/// <summary>
/// Finds what each posted line paid, and whether all of it can be reversed. The same checks run when a reversal is asked for
/// and again when it is carried out, because balances change in between.
/// </summary>
internal sealed class CheckoffReversalChecks(
    ICheckOffUnitOfWork unitOfWork,
    ICheckoffDepositReversals deposits,
    ICheckoffRepaymentReversals repayments)
{
    public const string AlreadyRequested = "A reversal of this line is already waiting.";

    public async Task<IReadOnlyDictionary<Guid, CheckoffLineParts>> FindPartsAsync(
        IReadOnlyCollection<CheckoffStagingRow> rows, CancellationToken cancellationToken)
    {
        var allocations = new List<CheckoffStagingLoanAllocation>();

        foreach (var ids in rows.Where(row => row.AmountForLoans > 0).Select(row => row.Id).Chunk(500))
        {
            allocations.AddRange(await unitOfWork.CheckoffStagingLoanAllocationRepository
                .ListAsync(q => q.Where(a => ids.Contains(a.CheckoffStagingRowId) && a.Amount != 0).OrderBy(a => a.Id), cancellationToken)
                .ConfigureAwait(false));
        }

        var savings = rows.Where(row => row.AmountForSavings > 0).Select(row => CheckoffReferences.Savings(row.Id));
        var shares = rows.Where(row => row.AmountForShares > 0).Select(row => CheckoffReferences.Shares(row.Id));
        var paidIn = await deposits.CheckAsync([.. savings, .. shares], cancellationToken).ConfigureAwait(false);
        var repaid = await repayments
            .CheckAsync([.. allocations.Select(allocation => CheckoffReferences.Loan(allocation.Id))], cancellationToken)
            .ConfigureAwait(false);

        var byRow = allocations.ToLookup(allocation => allocation.CheckoffStagingRowId);

        return rows.ToDictionary(row => row.Id, row => new CheckoffLineParts(PartsOf(row, byRow[row.Id], paidIn, repaid)));
    }

    /// <summary>
    /// Savings first, because a member can spend them while the rest is reversed. Loans last, because they may wait for Banking.
    /// </summary>
    private static List<CheckoffPart> PartsOf(
        CheckoffStagingRow row,
        IEnumerable<CheckoffStagingLoanAllocation> allocations,
        IReadOnlyDictionary<string, CheckoffPaymentCheck> paidIn,
        IReadOnlyDictionary<string, CheckoffPaymentCheck> repaid)
    {
        var parts = new List<CheckoffPart>();
        Add("Savings", CheckoffReferences.Savings(row.Id), paidIn, isLoan: false);
        Add("Shares", CheckoffReferences.Shares(row.Id), paidIn, isLoan: false);

        foreach (var allocation in allocations)
        {
            Add($"Loan {allocation.LoanNumber}", CheckoffReferences.Loan(allocation.Id), repaid, isLoan: true);
        }

        return parts;

        void Add(string title, string reference, IReadOnlyDictionary<string, CheckoffPaymentCheck> checks, bool isLoan)
        {
            if (checks.TryGetValue(reference, out var check))
            {
                parts.Add(new CheckoffPart(reference, title, isLoan, check));
            }
        }
    }

    /// <summary>What was posted for each line, and why its reversal cannot be asked for, or null.</summary>
    public async Task<IReadOnlyDictionary<Guid, string?>> FindProblemsAsync(
        IReadOnlyCollection<CheckoffStagingRow> rows, CancellationToken cancellationToken)
    {
        var parts = await FindPartsAsync(rows, cancellationToken).ConfigureAwait(false);
        var requested = new HashSet<Guid>();

        foreach (var ids in rows.Select(row => row.Id).Chunk(500))
        {
            requested.UnionWith(await unitOfWork.CheckoffReversalLineRepository
                .ListAsync(
                    q => q.Where(line => ids.Contains(line.CheckoffStagingRowId)
                        && (line.Status == CheckoffReversalLineStatus.Requested || line.Status == CheckoffReversalLineStatus.WaitingForBanking
                            || line.Status == CheckoffReversalLineStatus.PartlyReversed))
                        .Select(line => line.CheckoffStagingRowId),
                    cancellationToken)
                .ConfigureAwait(false));
        }

        return rows.ToDictionary(
            row => row.Id,
            row => requested.Contains(row.Id)
                ? row.ReversedAmount > 0 ? "It is partly reversed. The rest is retried from its reversal request." : AlreadyRequested
                : FindProblem(row, parts[row.Id]));
    }

    public static string? FindProblem(CheckoffStagingRow row, CheckoffLineParts parts) =>
        row.PostedAmount <= 0 ? "Nothing was posted for this line."
        : row.ReversedAmount >= row.PostedAmount ? "This line is already reversed."
        : row is { Status: CheckoffRowStatus.Validated, ExceptionReason: null }
            ? "This line is still being posted. If posting has stopped, retry the batch first."
        : parts.Posted != row.PostedAmount ? "What was posted does not match this line. Ask Accounting to check it first."
        : parts.Problem;
}
