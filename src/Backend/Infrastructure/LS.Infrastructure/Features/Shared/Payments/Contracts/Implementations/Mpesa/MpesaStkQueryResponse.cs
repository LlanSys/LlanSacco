using System.Text.Json.Serialization;

namespace LS.Infrastructure.Features.Shared.Payments.Contracts.Implementations.Mpesa;

internal sealed record MpesaStkQueryResponse(
    [property: JsonPropertyName("ResultCode"), JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] int? ResultCode)
{
    /// <summary>
    /// A payment status name, because the reconciliation worker acts on it. The codes mean the same as in the STK callback;
    /// no code, or 4999, means M-Pesa is still processing the payment.
    /// </summary>
    public string NormalizedStatus => ResultCode switch
    {
        null or 4999 => "Pending",
        0 => "Success",
        1032 => "Cancelled",
        _ => "Failed"
    };
}
