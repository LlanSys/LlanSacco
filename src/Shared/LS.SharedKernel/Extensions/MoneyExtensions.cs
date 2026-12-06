using System.Globalization;

namespace LS.SharedKernel.Extensions;

public static class MoneyExtensions
{
    /// <summary>
    /// Shows an amount as "KES 1,250.00". The "C" format is not used: its symbol depends on the host's culture,
    /// which in the containers has none and prints "¤".
    /// </summary>
    public static string ToKes(this decimal amount) => string.Create(CultureInfo.InvariantCulture, $"KES {amount:N2}");
}
