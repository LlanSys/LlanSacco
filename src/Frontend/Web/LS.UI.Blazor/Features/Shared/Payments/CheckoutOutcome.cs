namespace LS.UI.Blazor.Features.Shared.Payments;

/// <summary>
/// What the payments page does after asking for a checkout: open <see cref="RedirectUrl"/>, say that the customer must
/// approve the payment on their phone, or show an error.
/// </summary>
internal sealed record CheckoutOutcome(bool IsStarted, string? RedirectUrl, string? Message);
