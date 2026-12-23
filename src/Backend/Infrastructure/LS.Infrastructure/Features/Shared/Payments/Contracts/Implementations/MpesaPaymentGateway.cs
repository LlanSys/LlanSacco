using LS.Application.Features.Shared.Payments.Contracts.Interfaces;
using LS.Domain.Features.Shared.Payments.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.Shared.Payments.Contracts.Implementations.Mpesa;
using LS.Infrastructure.Logging;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Dtos.Utilities;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.SharedKernel.Features.Shared.Payments.Dtos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LS.Infrastructure.Features.Shared.Payments.Contracts.Implementations;

internal sealed partial class MpesaPaymentGateway(
    IHttpClientFactory httpClientFactory,
    IOptions<PaymentSettings> options,
    ICurrentTenantProvider tenantProvider,
    ILogger<MpesaPaymentGateway> logger) : IPaymentGateway, IMpesaC2BService
{
    private const string NotConfirmedMessage =
        "M-Pesa did not confirm this payment. The customer may still receive a prompt, so ask them before trying again.";

    private readonly MpesaPaymentSettings _settings = options.Value.Mpesa;

    /// <summary>The current workspace's PayBill; empty, so "not configured", when it has none.</summary>
    private MpesaWorkspaceSettings PayBill => _settings.ForWorkspace(tenantProvider.TenantId) ?? new MpesaWorkspaceSettings();

    public bool IsPaidToThisWorkspace(string? shortCode) =>
        !string.IsNullOrWhiteSpace(shortCode)
        && (string.Equals(shortCode.Trim(), PayBill.DirectPaymentShortCode.Trim(), StringComparison.Ordinal)
            || string.Equals(shortCode.Trim(), PayBill.ShortCode.Trim(), StringComparison.Ordinal));

    public async Task<AppResponse<PaymentInitiationResponse>> InitiateAsync(
        PaymentRecord record,
        PaymentInitiationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!IsConfiguredForInitiation())
        {
            return AppResponses.Failure<PaymentInitiationResponse>(
                "M-Pesa payment provider is not configured for this environment.");
        }

        if (string.IsNullOrWhiteSpace(request.PayerPhoneNumber))
        {
            return AppResponses.Failure<PaymentInitiationResponse>(
                "Payer phone number is required for M-Pesa payments.");
        }

        var promptRequested = false;

        try
        {
            var accessToken = await GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return AppResponses.Failure<PaymentInitiationResponse>(
                    "M-Pesa authentication failed. Please try again.");
            }

            var timestamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            var password = Convert.ToBase64String(
                Encoding.UTF8.GetBytes($"{PayBill.ShortCode}{PayBill.PassKey}{timestamp}"));

            var normalizedPhoneNumber = NormalizeMpesaPhone(request.PayerPhoneNumber);
            var accountRef = string.IsNullOrWhiteSpace(record.CustomerReference)
                ? PayBill.AccountReference
                : record.CustomerReference;

            var transactionDesc = string.IsNullOrWhiteSpace(record.Description)
                ? "Payment"
                : record.Description;

            var providerRequest = new MpesaStkPushRequest(
                PayBill.ShortCode,
                password,
                timestamp,
                "CustomerPayBillOnline",
                decimal.ToInt32(decimal.Round(record.Amount.Amount, 0, MidpointRounding.AwayFromZero)),
                normalizedPhoneNumber,
                PayBill.ShortCode,
                normalizedPhoneNumber,
                $"{CallbackUrl("stk-callback")}/{record.Id}",
                accountRef.Length > 12 ? accountRef[^12..] : accountRef,
                transactionDesc.Length > 13 ? transactionDesc[..13] : transactionDesc);

            using var httpClient = httpClientFactory.CreateClient("Payments.Mpesa");
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            promptRequested = true;

            using var response = await httpClient
                .PostAsJsonAsync(_settings.StkPushEndpoint, providerRequest, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var refused = await LogRefusalAsync(_settings.StkPushEndpoint, response, cancellationToken).ConfigureAwait(false);

                // A gateway in between can give up on a request that M-Pesa goes on to carry out. A server error counts as
                // M-Pesa's own answer only when it carries M-Pesa's error code.
                return response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.BadGateway
                        or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout
                    || ((int)response.StatusCode >= 500 && !refused)
                        ? NotConfirmed()
                        : AppResponses.Failure<PaymentInitiationResponse>(
                            "M-Pesa did not accept the payment request. Check the phone number and amount, then try again.");
            }

            using var stream = await response.Content
                .ReadAsStreamAsync(cancellationToken)
                .ConfigureAwait(false);

            var providerResponse = await JsonSerializer
                .DeserializeAsync<MpesaStkPushResponse>(stream, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            if (providerResponse is null || string.IsNullOrWhiteSpace(providerResponse.CheckoutRequestId))
            {
                return NotConfirmed();
            }

            return AppResponses.Success(
                "M-Pesa STK push initiated.",
                new PaymentInitiationResponse(
                    "Mpesa",
                    providerResponse.CheckoutRequestId,
                    string.Empty,
                    providerResponse.ResponseDescription ?? "Pending"));
        }
        catch (Exception ex)
        {
            HttpClientLogDefinitions.LogExternalApiError(logger, "POST", _settings.StkPushEndpoint, ex);

            return promptRequested
                ? NotConfirmed()
                : AppResponses.Failure<PaymentInitiationResponse>("M-Pesa payment provider is temporarily unavailable.");
        }
    }

    public async Task<AppResponse<PaymentStatusResponse>> GetStatusAsync(
        string paymentReference,
        string? provider = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(paymentReference);

        if (!IsConfiguredForStatus())
        {
            return AppResponses.Failure<PaymentStatusResponse>(
                "M-Pesa payment status is not configured for this environment.");
        }

        try
        {
            var accessToken = await GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return AppResponses.Failure<PaymentStatusResponse>(
                    "M-Pesa authentication failed. Please try again.");
            }

            var timestamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            var password = Convert.ToBase64String(
                Encoding.UTF8.GetBytes($"{PayBill.ShortCode}{PayBill.PassKey}{timestamp}"));

            var providerRequest = new MpesaStkQueryRequest(
                PayBill.ShortCode,
                password,
                timestamp,
                paymentReference);

            using var httpClient = httpClientFactory.CreateClient("Payments.Mpesa");
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using var response = await httpClient
                .PostAsJsonAsync(_settings.StkQueryEndpoint, providerRequest, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                HttpClientLogDefinitions.LogExternalApiWarning(
                    logger,
                    "POST",
                    _settings.StkQueryEndpoint,
                    (int)response.StatusCode);

                return AppResponses.Failure<PaymentStatusResponse>(
                    "M-Pesa payment status could not be retrieved.");
            }

            using var stream = await response.Content
                .ReadAsStreamAsync(cancellationToken)
                .ConfigureAwait(false);

            var providerResponse = await JsonSerializer
                .DeserializeAsync<MpesaStkQueryResponse>(stream, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            if (providerResponse is null)
            {
                return AppResponses.Failure<PaymentStatusResponse>(
                    "M-Pesa returned an incomplete payment status response.");
            }

            return AppResponses.Success(
                "M-Pesa payment status retrieved.",
                new PaymentStatusResponse("Mpesa", paymentReference, providerResponse.NormalizedStatus, 0m, "KES"));
        }
        catch (Exception ex)
        {
            HttpClientLogDefinitions.LogExternalApiError(logger, "POST", _settings.StkQueryEndpoint, ex);

            return AppResponses.Failure<PaymentStatusResponse>(
                "M-Pesa payment provider is temporarily unavailable.");
        }
    }

    public async Task<AppResponse<string>> RegisterUrlsAsync(CancellationToken cancellationToken = default)
    {
        if (!IsConfiguredForC2BRegistration())
        {
            return AppResponses.Failure<string>("M-Pesa C2B is not fully configured for URL registration.");
        }

        try
        {
            var accessToken = await GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return AppResponses.Failure<string>("M-Pesa authentication failed.");
            }

            var validationUrl = CallbackUrl("c2b-validation");
            var confirmationUrl = CallbackUrl("c2b-confirmation");

            var request = new MpesaC2BRegisterUrlRequest(
                PayBill.DirectPaymentShortCode,
                "Completed",
                confirmationUrl,
                validationUrl);

            using var httpClient = httpClientFactory.CreateClient("Payments.Mpesa");
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using var response = await httpClient
                .PostAsJsonAsync(_settings.C2BRegisterUrlEndpoint, request, cancellationToken)
                .ConfigureAwait(false);

            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                await LogRefusalAsync(_settings.C2BRegisterUrlEndpoint, response, cancellationToken).ConfigureAwait(false);
                return AppResponses.Failure<string>("M-Pesa did not accept the URL registration.");
            }

            return AppResponses.Success("C2B URLs registered successfully.", responseBody);
        }
        catch (Exception ex)
        {
            HttpClientLogDefinitions.LogExternalApiError(logger, "POST", _settings.C2BRegisterUrlEndpoint, ex);
            return AppResponses.Failure<string>("An error occurred during C2B URL registration.");
        }
    }

    public async Task<AppResponse<string>> SimulatePaymentAsync(decimal amount, string phoneNumber, string billRefNumber, CancellationToken cancellationToken = default)
    {
        if (!IsConfiguredForC2BSimulation())
        {
            return AppResponses.Failure<string>("M-Pesa C2B is not fully configured for simulation.");
        }

        try
        {
            var accessToken = await GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return AppResponses.Failure<string>("M-Pesa authentication failed.");
            }

            var request = new MpesaC2BSimulateRequest(
                PayBill.DirectPaymentShortCode,
                "CustomerPayBillOnline",
                decimal.ToInt32(decimal.Round(amount, 0, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture),
                NormalizeMpesaPhone(phoneNumber),
                billRefNumber);

            using var httpClient = httpClientFactory.CreateClient("Payments.Mpesa");
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using var response = await httpClient
                .PostAsJsonAsync(_settings.C2BSimulateEndpoint, request, cancellationToken)
                .ConfigureAwait(false);

            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                await LogRefusalAsync(_settings.C2BSimulateEndpoint, response, cancellationToken).ConfigureAwait(false);
                return AppResponses.Failure<string>("M-Pesa did not accept the payment simulation.");
            }

            return AppResponses.Success("C2B payment simulated successfully.", responseBody);
        }
        catch (Exception ex)
        {
            HttpClientLogDefinitions.LogExternalApiError(logger, "POST", _settings.C2BSimulateEndpoint, ex);
            return AppResponses.Failure<string>("An error occurred during C2B payment simulation.");
        }
    }

    private static AppResponse<PaymentInitiationResponse> NotConfirmed() =>
        AppResponses.Failure<PaymentInitiationResponse>(
            new AppError(ErrorType.Conflict, ErrorCodes.PaymentUnconfirmed, NotConfirmedMessage)) with
        {
            Message = NotConfirmedMessage
        };

    /// <summary>
    /// Logs M-Pesa's error code, never its text, which can repeat the customer's phone number. Returns whether there was
    /// a code to read.
    /// </summary>
    private async Task<bool> LogRefusalAsync(string endpoint, HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var code = ReadErrorCode(body);
        HttpClientLogDefinitions.LogMpesaRefusal(logger, endpoint, (int)response.StatusCode, code ?? "unreadable");
        return code is not null;
    }

    private static string? ReadErrorCode(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);

            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("errorCode", out var code)
                && code.ValueKind == JsonValueKind.String
                && ErrorCodePattern().IsMatch(code.GetString()!)
                    ? code.GetString()!
                    : null;
        }
        catch (JsonException)
        {
            // Not JSON, for example a proxy's error page. The caller logs that the code could not be read.
            return null;
        }
    }

    /// <summary>Daraja codes such as 400.002.02: groups of at most four digits, so never a phone number.</summary>
    [GeneratedRegex(@"^\d{1,4}(\.\d{1,4}){1,3}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ErrorCodePattern();

    private async Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        using var httpClient = httpClientFactory.CreateClient("Payments.Mpesa.Auth");
        var credentials = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{PayBill.ConsumerKey}:{PayBill.ConsumerSecret}"));

        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credentials);

        using var response = await httpClient
            .GetAsync(_settings.AuthEndpoint, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            HttpClientLogDefinitions.LogExternalApiWarning(
                logger,
                "GET",
                _settings.AuthEndpoint,
                (int)response.StatusCode);

            return null;
        }

        using var stream = await response.Content
            .ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);

        var providerResponse = await JsonSerializer
            .DeserializeAsync<MpesaAccessTokenResponse>(stream, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return providerResponse?.AccessToken;
    }

    /// <summary>
    /// The address M-Pesa reports to. It names the workspace, because M-Pesa sends nothing else that does.
    /// </summary>
    private string CallbackUrl(string action) =>
        $"{_settings.CallbackUrlBase.TrimEnd('/')}/api/v1/shared/payments/mobile-money/{action}/{tenantProvider.TenantId}";

    private bool IsConfiguredForInitiation() =>
        IsConfiguredForStk() &&
        Uri.TryCreate(_settings.CallbackUrlBase, UriKind.Absolute, out _);

    private bool IsConfiguredForStk() =>
        IsAuthConfigured() &&
        !string.IsNullOrWhiteSpace(PayBill.ShortCode) &&
        !string.IsNullOrWhiteSpace(PayBill.PassKey) &&
        !string.IsNullOrWhiteSpace(_settings.StkPushEndpoint);

    private bool IsConfiguredForStatus() =>
        IsConfiguredForStk() &&
        !string.IsNullOrWhiteSpace(_settings.StkQueryEndpoint);

    private bool IsAuthConfigured() =>
        !string.IsNullOrWhiteSpace(PayBill.ConsumerKey) &&
        !string.IsNullOrWhiteSpace(PayBill.ConsumerSecret) &&
        !string.IsNullOrWhiteSpace(_settings.AuthEndpoint) &&
        !string.IsNullOrWhiteSpace(_settings.BaseUrl);

    private bool IsConfiguredForC2BRegistration() =>
        IsAuthConfigured() &&
        !string.IsNullOrWhiteSpace(PayBill.DirectPaymentShortCode) &&
        !string.IsNullOrWhiteSpace(_settings.C2BRegisterUrlEndpoint) &&
        !string.IsNullOrWhiteSpace(_settings.CallbackUrlBase);

    private bool IsConfiguredForC2BSimulation() =>
        IsAuthConfigured() &&
        !string.IsNullOrWhiteSpace(PayBill.DirectPaymentShortCode) &&
        !string.IsNullOrWhiteSpace(_settings.C2BSimulateEndpoint);

    private static string NormalizeMpesaPhone(string phoneNumber)
    {
        var digits = new string(phoneNumber.Where(char.IsDigit).ToArray());
        return digits.StartsWith('0')
            ? $"254{digits[1..]}"
            : digits;
    }
}
