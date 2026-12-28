using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.CheckOff;

/// <summary>The rules the commands and the pages share.</summary>
internal static class CheckoffReversalRules
{
    public const string ApprovePermission = "checkoff.reverse.approve";

    /// <summary>Longer than the lines take, so by then nothing is reversing them any more.</summary>
    private static readonly TimeSpan GivenUpAfter = TimeSpan.FromMinutes(10);

    /// <summary>Why this person may not decide it, whatever its status; null when they may.</summary>
    /// <param name="batch">The batch whose lines it reverses, or null for a payment.</param>
    /// <param name="payment">The payment it reverses, or null for lines.</param>
    public static AppError? WhyNotIndependent(CheckoffReversal reversal, CheckoffBatch? batch, EmployerPayment? payment, string actor)
    {
        if (reversal.IsRequestedBy(actor))
        {
            return AppError.Forbidden("You asked for this reversal, so someone else must decide it.");
        }

        if (batch is not null && (batch.WasPreparedBy(actor) || batch.WasPostedBy(actor)))
        {
            return AppError.Forbidden("You uploaded, validated or posted this batch, so someone else must decide its reversal.");
        }

        return payment is not null && string.Equals(payment.CreatedBy, actor, StringComparison.OrdinalIgnoreCase)
            ? AppError.Forbidden("You recorded this payment, so someone else must decide its reversal.")
            : null;
    }

    /// <summary>Why this person cannot approve or reject the request, or null.</summary>
    public static AppError? WhyCannotDecide(CheckoffReversal reversal, CheckoffBatch? batch, EmployerPayment? payment, string actor) =>
        WhyNotIndependent(reversal, batch, payment, actor)
        ?? (reversal.Status == CheckoffReversalStatus.Pending ? null : AppError.Conflict("This request has already been decided."));

    /// <summary>Some lines are only partly reversed, or carrying it out stopped partway.</summary>
    public static bool CanRetry(CheckoffReversal reversal, bool hasPartlyReversedLines, DateTimeOffset now) => reversal.Status switch
    {
        CheckoffReversalStatus.Completed => hasPartlyReversedLines,
        CheckoffReversalStatus.Reversing => now - reversal.StartedAt > GivenUpAfter,
        _ => false
    };
}
