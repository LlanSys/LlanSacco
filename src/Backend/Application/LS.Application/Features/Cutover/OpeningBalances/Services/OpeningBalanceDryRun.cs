using LS.Application.Features.Loans.LoanProducts;
using LS.Application.Features.Banking.Ledger;
using LS.Domain.Features.Cutover.Entities;
using LS.Domain.Features.Cutover.Enums;
using LS.SharedKernel.Features.Cutover.Dtos;

namespace LS.Application.Features.Cutover.OpeningBalances.Services;

/// <summary>
/// Checks every row of a batch against the resolved lookups and compares member subledger totals with the opening
/// trial balance per control account. It only marks rows and builds the report; it writes nothing to any ledger.
/// </summary>
internal static class OpeningBalanceDryRun
{
    public sealed record Result(int ExceptionCount, int ControlDifferenceCount, OpeningBalanceControlReport Report);

    public static Result Run(OpeningBalanceBatch batch, IReadOnlyList<OpeningBalanceRow> rows, OpeningBalanceLookups lookups)
    {
        foreach (var row in rows)
        {
            var reason = Check(batch, row, lookups);
            row.Status = reason is null ? OpeningBalanceRowStatus.Validated : OpeningBalanceRowStatus.Exception;
            row.ExceptionReason = reason;
        }

        FlagDuplicates(rows);

        var ledger = rows.Where(r => r.Kind == OpeningBalanceRowKind.LedgerLine).ToList();
        var debits = ledger.Sum(r => r.Debit ?? 0);
        var credits = ledger.Sum(r => r.Credit ?? 0);

        // Every account any product is mapped to is a control account, even with no member rows: a ledger balance there
        // without member detail is a difference too.
        var glById = lookups.GlAccountsByCode.Values.ToDictionary(a => a.Id);
        var controlIds = lookups.ControlAccountsByProduct.Values
            .Concat(rows.Where(r => r.Kind != OpeningBalanceRowKind.LedgerLine && r.ResolvedGlAccountId.HasValue).Select(r => r.ResolvedGlAccountId!.Value))
            .Distinct()
            .Where(glById.ContainsKey);

        var controls = controlIds
            .Select(id =>
            {
                var account = glById[id];
                var subledger = rows.Where(r => r.Kind != OpeningBalanceRowKind.LedgerLine && r.ResolvedGlAccountId == id).Sum(r => r.Amount ?? 0);
                var lines = ledger.Where(r => r.ResolvedGlAccountId == id).ToList();
                var balance = account.IsDebitNormal
                    ? lines.Sum(r => (r.Debit ?? 0) - (r.Credit ?? 0))
                    : lines.Sum(r => (r.Credit ?? 0) - (r.Debit ?? 0));

                return new OpeningBalanceControlLine(account.Code, account.Name, account.Type, subledger, balance, balance - subledger);
            })
            .OrderBy(c => c.AccountCode, StringComparer.Ordinal)
            .ToList();

        var differences = controls.Count(c => c.Difference != 0)
            + (debits != credits ? 1 : 0)
            + (ledger.Count == 0 ? 1 : 0);

        var totals = rows.GroupBy(r => r.Kind.ToString())
            .ToDictionary(g => g.Key, g => g.Key == nameof(OpeningBalanceRowKind.LedgerLine) ? debits : g.Sum(r => r.Amount ?? 0));

        return new Result(
            rows.Count(r => r.Status == OpeningBalanceRowStatus.Exception),
            differences,
            new OpeningBalanceControlReport(debits, credits, controls, totals));
    }

    private static string? Check(OpeningBalanceBatch batch, OpeningBalanceRow row, OpeningBalanceLookups lookups)
    {
        row.ResolvedMemberId = null;
        row.ResolvedProductId = null;
        row.ResolvedGlAccountId = null;

        if (row.Kind == OpeningBalanceRowKind.LedgerLine)
        {
            if (row.AccountCode is null || !lookups.GlAccountsByCode.TryGetValue(row.AccountCode, out var account))
            {
                return "Unknown GL account code.";
            }

            if (!account.IsActive)
            {
                return "The GL account is inactive.";
            }

            var debit = row.Debit ?? 0;
            var credit = row.Credit ?? 0;

            if (debit < 0 || credit < 0 || (debit > 0) == (credit > 0))
            {
                return "A ledger line needs exactly one positive debit or credit.";
            }

            row.ResolvedGlAccountId = account.Id;
            return null;
        }

        if (row.MemberNumber is null || !lookups.MembersByNumber.TryGetValue(row.MemberNumber, out var member))
        {
            return "Unknown member number. Members must exist before their balances are imported.";
        }

        row.ResolvedMemberId = member.Id;

        if (row.ProductCode is null || !lookups.ProductsByCode.TryGetValue((row.Kind, row.ProductCode.ToUpperInvariant()), out var productId))
        {
            return $"Unknown {row.Kind.ToString().ToLowerInvariant()} product code.";
        }

        row.ResolvedProductId = productId;

        if (row.Amount is not > 0)
        {
            return "The amount must be positive.";
        }

        var subject = row.Kind switch
        {
            OpeningBalanceRowKind.Savings => BankingLedgerSubjects.SavingsProduct,
            OpeningBalanceRowKind.Deposit => BankingLedgerSubjects.DepositProduct,
            OpeningBalanceRowKind.Shares => BankingLedgerSubjects.ShareProduct,
            _ => LoanLedgerSubjects.LoanProduct
        };

        if (!lookups.ControlAccountsByProduct.TryGetValue((subject, productId), out var control))
        {
            return "The product has no ledger control account mapping in Accounting.";
        }

        row.ResolvedGlAccountId = control;

        return row.Kind switch
        {
            OpeningBalanceRowKind.Deposit when row.MaturityDate is null || row.MaturityDate <= batch.Cutoff
                => "A carried-over deposit must mature after the cutoff.",
            OpeningBalanceRowKind.Deposit when row.AccruedInterest is < 0
                => "Accrued interest cannot be negative.",
            OpeningBalanceRowKind.Shares when row.NumberOfShares is not > 0
                => "The number of shares must be positive.",
            OpeningBalanceRowKind.Loan => CheckLoan(batch, row),
            _ => null
        };
    }

    private static string? CheckLoan(OpeningBalanceBatch batch, OpeningBalanceRow row)
    {
        if (string.IsNullOrWhiteSpace(row.LoanNumber))
        {
            return "A loan needs its legacy loan number.";
        }

        if (row.OriginalPrincipal is not > 0 || row.Amount > row.OriginalPrincipal)
        {
            return "Outstanding principal must be positive and no more than the original principal.";
        }

        if (row.InterestRate is not (>= 0 and <= 100))
        {
            return "The interest rate must be between 0 and 100.";
        }

        if (row.OriginalTermMonths is not (>= 1 and <= 600) || row.RemainingTermMonths is not (>= 1 and <= 600) || row.RemainingTermMonths > row.OriginalTermMonths)
        {
            return "Terms must be 1-600 months, with the remaining term no longer than the original.";
        }

        if (row.DisbursementDate is null || row.DisbursementDate > batch.Cutoff)
        {
            return "A carried-over loan must have been disbursed by the cutoff.";
        }

        if (row.NextDueDate is null || row.NextDueDate <= batch.Cutoff)
        {
            return "The next instalment must fall after the cutoff.";
        }

        if (row.InterestArrears is < 0)
        {
            return "Interest arrears cannot be negative.";
        }

        return null;
    }

    // An opening must be an account's first entry, so one member cannot carry two openings for the same savings or
    // share product, and a legacy loan number can appear once. Deposits may legitimately repeat.
    private static void FlagDuplicates(IReadOnlyList<OpeningBalanceRow> rows)
    {
        var groups = rows
            .Where(r => r.Status == OpeningBalanceRowStatus.Validated)
            .GroupBy(r => r.Kind switch
            {
                OpeningBalanceRowKind.Savings or OpeningBalanceRowKind.Shares => $"{r.Kind}:{r.ResolvedMemberId}:{r.ResolvedProductId}",
                OpeningBalanceRowKind.Loan => $"Loan:{r.LoanNumber}",
                _ => $"row:{r.Id}"
            })
            .Where(g => g.Count() > 1);

        foreach (var row in groups.SelectMany(g => g))
        {
            row.Status = OpeningBalanceRowStatus.Exception;
            row.ExceptionReason = row.Kind == OpeningBalanceRowKind.Loan
                ? "The legacy loan number appears more than once."
                : "The member has more than one opening row for this product.";
        }
    }
}
