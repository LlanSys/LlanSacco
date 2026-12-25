using LS.SharedKernel.Features.CheckOff.Dtos;
using System.Globalization;
using System.Text;

namespace LS.SharedKernel.Features.CheckOff;

/// <summary>
/// Reads an employer's deductions from CSV. Columns are found by their headings, in any order. A member with several loans
/// has one more line per loan, with only the payroll number, the loan amount and the loan number.
/// </summary>
public static class CheckoffFile
{
    public const int MaxRows = 5000;
    public const int MaxBytes = 2 * 1024 * 1024;
    public const string Template = "Payroll Number,Name,Total,Savings,Shares,Loans,Loan Number";

    private const int MaxErrors = 20;
    private static readonly string[] Headings = [.. Template.Split(',').Select(Key)];

    public static CheckoffFileResult Parse(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var records = Split(content.TrimStart('\uFEFF'), out var isUnfinished);

        if (isUnfinished)
        {
            return Refuse("A quotation mark is opened but never closed.");
        }

        if (records.Count == 0)
        {
            return Refuse("The file is empty.");
        }

        var headings = records[0].Fields.Select(Key).ToList();

        if (headings.FirstOrDefault(heading => heading.Length > 0 && !Headings.Contains(heading, StringComparer.Ordinal)) is { } unknown)
        {
            return Refuse($"The column \"{records[0].Fields[headings.IndexOf(unknown)].Trim()}\" is not known. Use: {Template}.");
        }

        if (headings.Where(heading => heading.Length > 0).GroupBy(heading => heading, StringComparer.Ordinal).Any(group => group.Skip(1).Any()))
        {
            return Refuse("Two columns have the same heading.");
        }

        if (!headings.Contains("payrollnumber", StringComparer.Ordinal))
        {
            return Refuse($"The first line must hold the column headings: {Template}.");
        }

        var rows = new List<CheckoffRowRequest>();
        var byPayrollNumber = new Dictionary<string, int>(StringComparer.Ordinal);
        var errors = new List<string>();

        foreach (var (line, fields) in records.Skip(1))
        {
            var row = Read(headings, fields, out var problem);

            if (row is null)
            {
                errors.Add(string.Create(CultureInfo.InvariantCulture, $"Line {line}: {problem}"));
            }
            else if (byPayrollNumber.TryGetValue(row.PayrollNumber, out var index) && IsAnotherLoan(rows[index], row))
            {
                var first = rows[index];
                rows[index] = first with { Total = first.Total + row.Total, Loans = [.. first.Loans ?? [], .. row.Loans!] };
            }
            else
            {
                // A repeated payroll number stays as its own row, so validation points it out.
                byPayrollNumber.TryAdd(row.PayrollNumber, rows.Count);
                rows.Add(row);
            }

            if (errors.Count == MaxErrors)
            {
                break;
            }
        }

        if (errors.Count == 0 && rows.Count == 0)
        {
            errors.Add("The file has no deductions.");
        }
        else if (rows.Count > MaxRows)
        {
            errors.Add(string.Create(CultureInfo.InvariantCulture, $"The file has {rows.Count:N0} members. Split it into files of up to {MaxRows:N0}."));
        }

        return errors.Count == 0 ? new CheckoffFileResult(rows, []) : new CheckoffFileResult([], errors);
    }

    private static bool IsAnotherLoan(CheckoffRowRequest first, CheckoffRowRequest next) =>
        first.HasSplit
        && next is { Savings: 0, Shares: 0, Loans.Count: 1 }
        && first.Loans?.Any(loan => string.Equals(loan.LoanNumber, next.Loans[0].LoanNumber, StringComparison.Ordinal)) != true;

    private static CheckoffRowRequest? Read(List<string> headings, IReadOnlyList<string> fields, out string problem)
    {
        string Text(string heading)
        {
            var index = headings.IndexOf(heading);
            return index >= 0 && index < fields.Count ? fields[index].Trim() : string.Empty;
        }

        problem = string.Empty;
        var amounts = new Dictionary<string, decimal>(StringComparer.Ordinal);

        foreach (var heading in (string[])["total", "savings", "shares", "loans"])
        {
            var text = Text(heading);

            if (text.Length == 0)
            {
                continue;
            }

            if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)
                || amount < 0
                || amount != decimal.Round(amount, 2))
            {
                problem = $"\"{text}\" is not an amount.";
                return null;
            }

            amounts[heading] = amount;
        }

        var payrollNumber = Text("payrollnumber");
        var loanNumber = Text("loannumber");
        var savings = amounts.GetValueOrDefault("savings");
        var shares = amounts.GetValueOrDefault("shares");
        var loans = amounts.GetValueOrDefault("loans");
        var split = savings + shares + loans;
        var total = amounts.GetValueOrDefault("total", split);

        problem = payrollNumber.Length == 0 ? "The payroll number is missing."
            : loans > 0 && loanNumber.Length == 0 ? "The loan amount has no loan number."
            : loans == 0 && loanNumber.Length > 0 ? "The loan number has no loan amount."
            : total == 0 ? "There is no amount."
            : split > 0 && split != total ? "Savings, shares and loans do not add up to the total."
            : string.Empty;

        return problem.Length > 0
            ? null
            : new CheckoffRowRequest(payrollNumber, Text("name"), total, savings, shares, loans > 0 ? [new CheckoffLoanRequest(loanNumber, loans)] : null);
    }

    private static CheckoffFileResult Refuse(string error) => new([], [error]);

    private static string Key(string heading) =>
        string.Concat(heading.Where(char.IsAsciiLetterOrDigit)).ToLowerInvariant();

    /// <summary>The lines that hold something, with their numbers in the file. Quoted fields may hold separators and line breaks.</summary>
    private static List<(int Line, IReadOnlyList<string> Fields)> Split(string content, out bool isUnfinished)
    {
        // Spreadsheets write semicolons where a comma is the decimal sign.
        var heading = content.AsSpan(0, content.AsSpan().IndexOfAny('\r', '\n') is var end and >= 0 ? end : content.Length);
        var separator = heading.Contains(',') ? ',' : heading.Contains(';') ? ';' : heading.Contains('\t') ? '\t' : ',';

        var records = new List<(int, IReadOnlyList<string>)>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var isQuoted = false;
        var line = 1;
        var startedAt = 1;

        void EndRecord()
        {
            fields.Add(field.ToString());
            field.Clear();

            if (fields.Exists(text => !string.IsNullOrWhiteSpace(text)))
            {
                records.Add((startedAt, fields));
            }

            fields = [];
        }

        for (var i = 0; i < content.Length; i++)
        {
            var character = content[i];

            if (character == '\n' || (character == '\r' && (i + 1 == content.Length || content[i + 1] != '\n')))
            {
                line++;
            }

            if (isQuoted)
            {
                if (character != '"')
                {
                    field.Append(character);
                }
                else if (i + 1 < content.Length && content[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else
                {
                    isQuoted = false;
                }
            }
            else if (character == '"' && string.IsNullOrWhiteSpace(field.ToString()))
            {
                field.Clear();
                isQuoted = true;
            }
            else if (character == separator)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else if (character is '\n' or '\r')
            {
                if (character == '\r' && i + 1 < content.Length && content[i + 1] == '\n')
                {
                    continue;
                }

                EndRecord();
                startedAt = line;
            }
            else
            {
                field.Append(character);
            }
        }

        EndRecord();
        isUnfinished = isQuoted;
        return records;
    }
}
