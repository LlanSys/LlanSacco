using LS.Domain.Features.Banking.Reversals.Entities;
using LS.Domain.Features.Banking.Reversals.Enums;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.Banking.Reversals;

/// <summary>Who may approve or reject a reversal.</summary>
internal static class ReversalReview
{
    /// <summary>Why this person cannot decide the request, or null.</summary>
    public static AppError? FindProblem(BankingReversal reversal, string actor)
    {
        if (reversal.IsRequestedBy(actor))
        {
            return AppError.Forbidden("You asked for this reversal, so someone else must decide it.");
        }

        if (reversal.WasPostedBy(actor))
        {
            return AppError.Forbidden("You recorded this transaction, so someone else must decide its reversal.");
        }

        return reversal.Status == BankingReversalStatus.Pending ? null : AppError.Conflict("This request has already been decided.");
    }
}
