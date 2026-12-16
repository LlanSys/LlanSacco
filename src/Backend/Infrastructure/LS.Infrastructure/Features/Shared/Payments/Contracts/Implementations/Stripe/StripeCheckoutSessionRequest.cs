using System.Globalization;

namespace LS.Infrastructure.Features.Shared.Payments.Contracts.Implementations.Stripe;

internal sealed record StripeCheckoutSessionRequest(
    string Mode,
    string SuccessUrl,
    string CancelUrl,
    string ClientReferenceId,
    string Currency,
    string UnitAmount,
    string ProductName,
    Guid WorkspaceId)
{
    /// <summary>The metadata Stripe repeats in the session's signed events, so the webhook knows the workspace.</summary>
    internal const string WorkspaceMetadataKey = "workspace_id";

    public static StripeCheckoutSessionRequest From(
        decimal amount,
        string currency,
        string description,
        string customerReference,
        string callbackUrl,
        string? configuredSuccessUrl,
        string? configuredCancelUrl,
        Guid workspaceId)
    {
        var unitAmount = decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero)
            .ToString("0", CultureInfo.InvariantCulture);

        var successUrl = string.IsNullOrWhiteSpace(configuredSuccessUrl)
            ? callbackUrl
            : configuredSuccessUrl;

        var cancelUrl = string.IsNullOrWhiteSpace(configuredCancelUrl)
            ? callbackUrl
            : configuredCancelUrl;

        return new StripeCheckoutSessionRequest(
            "payment",
            successUrl,
            cancelUrl,
            customerReference,
            currency.ToLowerInvariant(),
            unitAmount,
            description,
            workspaceId);
    }

    public Dictionary<string, string> ToFormFields() => new()
    {
        ["mode"] = Mode,
        ["success_url"] = SuccessUrl,
        ["cancel_url"] = CancelUrl,
        ["client_reference_id"] = ClientReferenceId,
        [$"metadata[{WorkspaceMetadataKey}]"] = WorkspaceId.ToString(),
        ["line_items[0][quantity]"] = "1",
        ["line_items[0][price_data][currency]"] = Currency,
        ["line_items[0][price_data][unit_amount]"] = UnitAmount,
        ["line_items[0][price_data][product_data][name]"] = ProductName
    };
}
