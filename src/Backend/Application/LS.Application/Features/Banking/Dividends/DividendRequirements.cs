using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Features.Banking.Dividends;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.Banking.Dividends;

/// <param name="ReserveRequired">What the year must move to the statutory reserve.</param>
/// <param name="ReserveRecorded">What staff have moved so far.</param>
/// <param name="ReservePosted">The part of it that has reached the ledger.</param>
/// <param name="Capital">The capital requirements, as they would stand after the dividend.</param>
public sealed record DividendRequirements(
    int Year,
    LedgerSurplus Surplus,
    decimal ReserveRequired,
    decimal ReserveRecorded,
    decimal ReservePosted,
    IReadOnlyList<CapitalCheck> Capital)
{
    public bool IsReserveSetAside => ReservePosted >= ReserveRequired;

    /// <summary>The surplus less any reserve transfer the ledger does not show yet.</summary>
    public decimal LeftToShare => Math.Max(0, Surplus.Undistributed - Math.Max(0, ReserveRequired - ReservePosted));

    /// <summary>
    /// SACCO rules allow a dividend only from a year that made a surplus, and only out of what is left after transfers to
    /// reserves. Null when the dividend is allowed.
    /// </summary>
    public AppError? CheckSurplus(decimal dividend)
    {
        if (Surplus.ForYear <= 0)
        {
            return AppError.BusinessRule($"The accounts show no surplus for {Year}, so no dividend can be paid.");
        }

        return dividend > LeftToShare
            ? AppError.BusinessRule(
                FormattableString.Invariant($"The dividend of {dividend:N2} is more than the {LeftToShare:N2} surplus left to share out."))
            : null;
    }

    /// <summary>A dividend is final only once reserves are set aside, and only if the SACCO keeps enough capital.</summary>
    public AppError? CheckApproval(decimal dividend)
    {
        if (CheckSurplus(dividend) is { } problem)
        {
            return problem;
        }

        if (!IsReserveSetAside)
        {
            return AppError.BusinessRule(ReserveRecorded >= ReserveRequired
                ? $"The {Year} reserve transfer has not reached the accounts yet. Try again in a minute."
                : FormattableString.Invariant(
                    $"Move {ReserveRequired - ReserveRecorded:N2} of the {Year} surplus to the statutory reserve before approving its dividend."));
        }

        var unmet = Capital.Where(check => !check.IsMet).Select(check => check.Name).ToList();

        return unmet.Count > 0
            ? AppError.BusinessRule($"The SACCO would not have enough capital after this dividend: {string.Join(", ", unmet)}.")
            : null;
    }
}
