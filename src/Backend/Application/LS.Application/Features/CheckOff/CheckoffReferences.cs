using LS.Application.Features.Accounting.Contracts;

namespace LS.Application.Features.CheckOff;

/// <summary>The reference each payment of a line is made with, so that posting it again repeats nothing.</summary>
internal static class CheckoffReferences
{
    public static string Savings(Guid rowId) => $"{CheckoffPayments.ReferencePrefix}{rowId:N}:S";

    public static string Shares(Guid rowId) => $"{CheckoffPayments.ReferencePrefix}{rowId:N}:H";

    public static string Loan(Guid allocationId) => $"{CheckoffPayments.ReferencePrefix}{allocationId:N}";

    /// <summary>The loan allocation a receipt number was made from, or null.</summary>
    public static Guid? FindLoanAllocation(string receiptNumber) =>
        CheckoffPayments.IsCheckoff(receiptNumber)
        && Guid.TryParseExact(receiptNumber[CheckoffPayments.ReferencePrefix.Length..], "N", out var allocationId)
            ? allocationId
            : null;
}
