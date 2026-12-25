using LS.Application.Features.Accounting.Contracts.Interfaces;

namespace LS.Application.Features.Accounting.Contracts;

/// <summary>
/// How payments made by checkoff are recognised, and where the money they stand for is owed. Kept with the ledger contracts
/// because Banking and Loans record these payments without depending on CheckOff.
/// </summary>
public static class CheckoffPayments
{
    /// <summary>What the payment references and receipts of checkoff start with.</summary>
    public const string ReferencePrefix = "CHK:";

    public const string ReceivableSubject = "EMPLOYER_RECEIVABLE";
    public const string ReceivableAccount = "1310";

    /// <summary>Deducted money is owed by the employer until it is paid over.</summary>
    public static LedgerSubjectKey EmployerReceivable { get; } = new(ReceivableSubject, Guid.Empty, ReceivableAccount);

    public static bool IsCheckoff(string? reference) => reference?.StartsWith(ReferencePrefix, StringComparison.Ordinal) == true;

    /// <summary>Who owes the money of a recorded payment, or null when it reached the payment channel directly.</summary>
    public static LedgerSubjectKey? OwedBy(string? reference) => IsCheckoff(reference) ? EmployerReceivable : null;
}
