using LS.Domain.Features.Cutover.Entities;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace LS.Application.Features.Cutover.OpeningBalances.Services;

/// <summary>
/// A SHA-256 fingerprint of everything the approver approves: the cutoff, mapping version and every uploaded field of
/// every row in row order. Taken at the dry run and re-checked at approval.
/// </summary>
internal static class OpeningBalanceContentHash
{
    public static string Compute(OpeningBalanceBatch batch, IEnumerable<OpeningBalanceRow> rows)
    {
        var text = new StringBuilder()
            .Append(batch.Cutoff.UtcTicks.ToString(CultureInfo.InvariantCulture)).Append('|')
            .Append(batch.MappingVersion).Append('\n');

        foreach (var r in rows.OrderBy(r => r.RowNumber))
        {
            text.AppendJoin('|',
                r.RowNumber.ToString(CultureInfo.InvariantCulture), r.SourceRowId, r.Kind.ToString(), r.MemberNumber, r.ProductCode, r.AccountCode,
                Format(r.Amount), Format(r.AccruedInterest), r.NumberOfShares?.ToString(CultureInfo.InvariantCulture), r.LoanNumber,
                Format(r.OriginalPrincipal), Format(r.InterestRate), r.OriginalTermMonths?.ToString(CultureInfo.InvariantCulture),
                r.RemainingTermMonths?.ToString(CultureInfo.InvariantCulture), Format(r.DisbursementDate), Format(r.NextDueDate),
                Format(r.MaturityDate), Format(r.InterestArrears), Format(r.Debit), Format(r.Credit))
                .Append('\n');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static string Format(decimal? value) => value?.ToString("0.####", CultureInfo.InvariantCulture) ?? string.Empty;

    private static string Format(DateTimeOffset? value) => value?.UtcTicks.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
}
