using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Payments.Dtos;

namespace LS.UI.Blazor.Features.Shared.Payments;

internal static class PaymentCheckoutRules
{
    private const string NotStarted = "Payment checkout could not be started.";

    public static bool IsMpesa(string? provider) => string.Equals(provider, "Mpesa", StringComparison.OrdinalIgnoreCase);

    /// <summary>M-Pesa moves whole shillings only, and the API refuses anything else.</summary>
    public static string? AmountError(string? provider, decimal amount) =>
        IsMpesa(provider) && amount != decimal.Truncate(amount)
            ? "M-Pesa takes whole shillings only. Remove the cents."
            : null;

    /// <summary>
    /// A missing checkout URL is an error only for a provider that redirects. M-Pesa has no page to open: it sends a
    /// prompt to the customer's phone.
    /// </summary>
    public static CheckoutOutcome OutcomeOf(
        AppResponse<PaymentInitiationResponse> response,
        PaymentInitiationRequest request,
        bool redirectsToCheckout)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(request);

        if (!response.IsSuccess)
        {
            return new(false, null, string.IsNullOrWhiteSpace(response.Message) ? NotStarted : response.Message);
        }

        if (!string.IsNullOrWhiteSpace(response.Data?.CheckoutUrl))
        {
            return new(true, response.Data.CheckoutUrl, null);
        }

        return response.Data is null || redirectsToCheckout
            ? new(false, null, NotStarted)
            : new(true, null, $"Payment prompt sent to {request.PayerPhoneNumber}. The customer must enter their PIN to pay {request.Currency} {request.Amount:N0}.");
    }
}
