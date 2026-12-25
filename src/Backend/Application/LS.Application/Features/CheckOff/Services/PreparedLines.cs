using LS.Application.Features.Banking.Contracts;
using LS.Application.Features.Loans.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.SharedKernel.Extensions;

namespace LS.Application.Features.CheckOff.Services;

internal sealed class PreparedLines(
    IReadOnlyDictionary<Guid, string> splitProblems,
    CheckoffDepositCheck deposits,
    ILookup<Guid, CheckoffStagingLoanAllocation> allocations,
    IReadOnlyDictionary<string, RepayableLoan> loans)
{
    /// <summary>Why a line with only a total could not be split, or null.</summary>
    public string? FindSplitProblem(CheckoffStagingRow row) => splitProblems.GetValueOrDefault(row.Id);

    /// <summary>What Banking or Loans would refuse, or null.</summary>
    public string? FindProblem(CheckoffStagingRow row, Guid memberId)
    {
        if (row.AmountForSavings > 0 && deposits.SavingsProblem is { } savingsProblem)
        {
            return savingsProblem;
        }

        if (row.AmountForShares > 0)
        {
            if (deposits.SharesProblem is { } sharesProblem)
            {
                return sharesProblem;
            }

            if (deposits.SharePrice <= 0 || row.AmountForShares % deposits.SharePrice != 0)
            {
                return $"{row.AmountForShares.ToKes()} does not buy whole shares. One share costs {deposits.SharePrice.ToKes()}.";
            }
        }

        return allocations[row.Id].Select(allocation => FindLoanProblem(allocation, memberId)).FirstOrDefault(problem => problem is not null);
    }

    private string? FindLoanProblem(CheckoffStagingLoanAllocation allocation, Guid memberId)
    {
        if (allocation.LoanNumber is not { } number || !loans.TryGetValue(number, out var loan))
        {
            return $"Loan {allocation.LoanNumber} was not found.";
        }

        return loan.MemberId != memberId ? $"Loan {number} belongs to another member."
            : !loan.CanRepay ? $"Loan {number} is not being repaid."
            : allocation.Amount > loan.Owed ? $"Loan {number} owes {loan.Owed.ToKes()}, less than the deduction of {allocation.Amount.ToKes()}."
            : null;
    }
}
