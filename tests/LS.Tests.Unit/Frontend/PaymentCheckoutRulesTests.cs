using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Payments.Dtos;
using LS.UI.Blazor.Features.Shared.Payments;

namespace LS.Tests.Unit.Frontend;

/// <summary>
/// M-Pesa has no checkout page: the customer approves on their phone. A started M-Pesa payment must not look like a
/// failure, or the user sends a second one.
/// </summary>
public sealed class PaymentCheckoutRulesTests
{
    private const string CheckoutUrl = "https://checkout.example/session";
    private const string Phone = "254700000001";

    [Fact]
    public void AStartedMpesaPaymentSaysAPromptWasSentToThePhone()
    {
        var response = AppResponses.Success(
            "M-Pesa STK push initiated.",
            new PaymentInitiationResponse("Mpesa", "ws_CO_1", string.Empty, "Pending"));

        var outcome = PaymentCheckoutRules.OutcomeOf(response, Request("Mpesa", "KES"), redirectsToCheckout: false);

        Assert.True(outcome.IsStarted);
        Assert.Null(outcome.RedirectUrl);
        Assert.Contains(Phone, outcome.Message, StringComparison.Ordinal);
        Assert.Contains("KES 100", outcome.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AStripeCheckoutRedirects()
    {
        var response = AppResponses.Success(
            "Stripe checkout session created.",
            new PaymentInitiationResponse("Stripe", "cs_1", CheckoutUrl, "open"));

        var outcome = PaymentCheckoutRules.OutcomeOf(response, Request("Stripe", "USD"), redirectsToCheckout: true);

        Assert.True(outcome.IsStarted);
        Assert.Equal(CheckoutUrl, outcome.RedirectUrl);
    }

    [Fact]
    public void ARedirectProviderWithoutACheckoutUrlIsAnErrorAndNotItsSuccessMessage()
    {
        var response = AppResponses.Success(
            "Stripe checkout session created.",
            new PaymentInitiationResponse("Stripe", "cs_1", string.Empty, "open"));

        var outcome = PaymentCheckoutRules.OutcomeOf(response, Request("Stripe", "USD"), redirectsToCheckout: true);

        Assert.False(outcome.IsStarted);
        Assert.Null(outcome.RedirectUrl);
        Assert.Equal("Payment checkout could not be started.", outcome.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFailureShowsItsOwnMessage(bool redirectsToCheckout)
    {
        var response = AppResponses.Failure<PaymentInitiationResponse>("The payment service is unavailable.");

        var outcome = PaymentCheckoutRules.OutcomeOf(response, Request("Mpesa", "KES"), redirectsToCheckout);

        Assert.False(outcome.IsStarted);
        Assert.Null(outcome.RedirectUrl);
        Assert.Equal("The payment service is unavailable.", outcome.Message);
    }

    [Fact]
    public void ASuccessWithoutDataIsAnError()
    {
        var response = AppResponses.Success<PaymentInitiationResponse>("Done", null);

        Assert.False(PaymentCheckoutRules.OutcomeOf(response, Request("Mpesa", "KES"), redirectsToCheckout: false).IsStarted);
    }

    [Fact]
    public void OnlyMpesaRefusesCents()
    {
        Assert.NotNull(PaymentCheckoutRules.AmountError("Mpesa", 100.50m));
        Assert.Null(PaymentCheckoutRules.AmountError("Mpesa", 100.00m));
        Assert.Null(PaymentCheckoutRules.AmountError("Stripe", 100.50m));
    }

    private static PaymentInitiationRequest Request(string provider, string currency) => new(
        100m,
        currency,
        "Test payment",
        "https://app.example/payments/success",
        PayerPhoneNumber: Phone,
        Provider: provider);
}
