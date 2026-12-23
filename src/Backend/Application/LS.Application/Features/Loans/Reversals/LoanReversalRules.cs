using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Reversals.Entities;
using LS.Domain.Features.Loans.Reversals.Enums;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.Loans.Reversals;

/// <summary>The rules the commands and the pages share.</summary>
internal static class LoanReversalRules
{
    public const string AlreadyReversed = "This transaction has already been reversed.";
    public const string AlreadyRequested = "A reversal of this transaction is already waiting.";

    /// <summary>What the receipts of repayments made by checkoff start with.</summary>
    private const string CheckoffPrefix = "CHK:";

    /// <summary>Why a repayment with this receipt is never reversed here, or null.</summary>
    public static string? WhyNever(string? receiptNumber) =>
        receiptNumber?.StartsWith(CheckoffPrefix, StringComparison.Ordinal) == true
            ? "It was made by checkoff, so it is corrected there."
            : null;

    /// <summary>Why nothing may change on the loan until Banking answers, or null.</summary>
    public static AppError? WhyLocked(LoanApplication loan) =>
        loan.PendingReversalId is null
            ? null
            : AppError.Conflict("A reversal on this loan is waiting for Banking. Try again in a minute.");

    /// <summary>Why this person cannot approve or reject the request, or null.</summary>
    public static AppError? WhyCannotDecide(LoanReversal reversal, string actor)
    {
        if (reversal.IsRequestedBy(actor))
        {
            return AppError.Forbidden("You asked for this reversal, so someone else must decide it.");
        }

        if (reversal.WasPostedBy(actor))
        {
            return AppError.Forbidden("You recorded this transaction, so someone else must decide its reversal.");
        }

        return reversal.Status == LoanReversalStatus.Pending ? null : AppError.Conflict("This request has already been decided.");
    }
}
