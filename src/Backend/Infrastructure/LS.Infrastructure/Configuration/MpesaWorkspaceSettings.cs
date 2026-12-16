namespace LS.Infrastructure.Configuration;

/// <summary>One workspace's own PayBill and the Daraja credentials that go with it.</summary>
public sealed class MpesaWorkspaceSettings
{
    public string ConsumerKey { get; set; } = string.Empty;
    public string ConsumerSecret { get; set; } = string.Empty;
    public string ShortCode { get; set; } = string.Empty; // For STK Push
    public string C2BShortCode { get; set; } = string.Empty; // For C2B, when it differs from ShortCode
    public string PassKey { get; set; } = string.Empty;
    public string AccountReference { get; set; } = "LlanSacco";

    /// <summary>The PayBill that direct customer payments go to.</summary>
    public string DirectPaymentShortCode => string.IsNullOrWhiteSpace(C2BShortCode) ? ShortCode : C2BShortCode;
}
