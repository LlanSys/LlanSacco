using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Domain.Shared.ValueObjects;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.Banking.Dividends;

internal static class DividendRules
{
    /// <summary>
    /// SACCO rules allow a dividend only from a year that made a surplus, and only out of what is left after transfers to
    /// reserves. Null when the dividend is allowed.
    /// </summary>
    public static async Task<AppError?> CheckSurplusAsync(
        ILedgerSurplus ledgerSurplus,
        FinancialYear year,
        decimal dividend,
        CancellationToken cancellationToken)
    {
        var surplus = await ledgerSurplus.GetAsync(year, cancellationToken).ConfigureAwait(false);

        if (surplus.ForYear <= 0)
        {
            return AppError.BusinessRule($"The accounts show no surplus for {year.Year}, so no dividend can be paid.");
        }

        return dividend > surplus.Undistributed
            ? AppError.BusinessRule(
                FormattableString.Invariant(
                    $"The dividend of {dividend:N2} is more than the {Math.Max(0, surplus.Undistributed):N2} surplus left to share out."))
            : null;
    }
}
