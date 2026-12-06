using System.Text;

namespace LS.UI.Blazor.Components.Shared;

/// <summary>Display helpers for values the API sends as identifiers.</summary>
internal static class UiText
{
    /// <summary>Splits a PascalCase or snake_case value into words: <c>PendingApproval</c> becomes "Pending Approval".</summary>
    public static string Words(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var text = value.Trim().Replace('_', ' ');
        var builder = new StringBuilder(text.Length + 4);

        for (var index = 0; index < text.Length; index++)
        {
            var current = text[index];

            if (index > 0 && char.IsUpper(current) && text[index - 1] != ' '
                && (char.IsLower(text[index - 1]) || (index + 1 < text.Length && char.IsLower(text[index + 1]))))
            {
                builder.Append(' ');
            }

            builder.Append(current);
        }

        return builder.ToString();
    }
}
