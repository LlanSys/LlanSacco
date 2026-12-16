using LS.Application.Features.Shared.Payments.Contracts.Interfaces;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.SharedKernel.Features.Shared.Payments.Dtos;

using Microsoft.Extensions.Options;

namespace LS.Infrastructure.Features.Shared.Payments.Contracts.Implementations;

internal sealed class PaymentProviderCatalog(
    IOptions<PaymentSettings> options,
    ICurrentTenantProvider tenantProvider) : IPaymentProviderCatalog
{
    public bool IsMpesa(string? requestedProvider) =>
        PaymentProviderParser.Parse(string.IsNullOrWhiteSpace(requestedProvider) ? options.Value.Provider : requestedProvider)
            is PaymentProviderKind.Mpesa;

    public IReadOnlyCollection<PaymentProviderCapabilityResponse> GetCapabilities()
    {
        var settings = options.Value;
        var stripeConfigured = IsStripeConfigured(settings.Stripe);
        var mpesaConfigured = IsMpesaConfigured(settings.Mpesa, tenantProvider.TenantId);

        return
        [
            new(
                "Stripe",
                "Card checkout",
                true,
                stripeConfigured,
                GetStripeEnvironment(settings.Stripe),
                true,
                false,
                false),
            new(
                "Mpesa",
                "M-Pesa mobile money",
                true,
                mpesaConfigured,
                settings.Mpesa.Environment,
                false,
                true,
                true),
        ];
    }

    private static bool IsStripeConfigured(StripePaymentSettings settings) =>
        !string.IsNullOrWhiteSpace(settings.SecretKey) &&
        !string.IsNullOrWhiteSpace(settings.CheckoutSessionsEndpoint) &&
        !string.IsNullOrWhiteSpace(settings.WebhookSigningSecret) &&
        Uri.TryCreate(settings.SuccessUrl, UriKind.Absolute, out _) &&
        Uri.TryCreate(settings.CancelUrl, UriKind.Absolute, out _);

    private static bool IsMpesaConfigured(MpesaPaymentSettings settings, Guid workspaceId) =>
        settings.ForWorkspace(workspaceId) is { } payBill &&
        !string.IsNullOrWhiteSpace(payBill.ConsumerKey) &&
        !string.IsNullOrWhiteSpace(payBill.ConsumerSecret) &&
        !string.IsNullOrWhiteSpace(payBill.ShortCode) &&
        !string.IsNullOrWhiteSpace(payBill.PassKey) &&
        Uri.TryCreate(settings.CallbackUrlBase, UriKind.Absolute, out _);

    private static string GetStripeEnvironment(StripePaymentSettings settings) =>
        settings.SecretKey.StartsWith("sk_live_", StringComparison.OrdinalIgnoreCase) ? "Live" : "Test";
}
