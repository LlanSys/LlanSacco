namespace LS.Infrastructure.Configuration;

public sealed class MpesaPaymentSettings
{
    public string Environment { get; set; } = "Sandbox"; // "Sandbox" or "Live"

    /// <summary>
    /// The PayBill of each workspace, by workspace ID. Safaricom keeps one confirmation URL per PayBill, so a PayBill
    /// belongs to one workspace. A workspace that is not listed cannot take M-Pesa payments.
    /// </summary>
    public Dictionary<string, MpesaWorkspaceSettings> Workspaces { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    // Explicit endpoints (can be derived from Environment, but good for overriding)
    public string BaseUrl => IsLive
        ? "https://api.safaricom.co.ke"
        : "https://sandbox.safaricom.co.ke";

    public string AuthEndpoint { get; set; } = "/oauth/v1/generate?grant_type=client_credentials";
    public string StkPushEndpoint { get; set; } = "/mpesa/stkpush/v1/processrequest";
    public string StkQueryEndpoint { get; set; } = "/mpesa/stkpushquery/v1/query";
    public string C2BRegisterUrlEndpoint { get; set; } = "/mpesa/c2b/v1/registerurl";
    public string C2BSimulateEndpoint { get; set; } = "/mpesa/c2b/v1/simulate";

    /// <summary>The public address of this API. The callback paths, ending in the workspace ID, are added to it.</summary>
    public string CallbackUrlBase { get; set; } = string.Empty;

    private bool IsLive => Environment.Equals("Live", StringComparison.OrdinalIgnoreCase);

    public MpesaWorkspaceSettings? ForWorkspace(Guid workspaceId) =>
        Workspaces.FirstOrDefault(entry => Guid.TryParse(entry.Key, out var id) && id == workspaceId).Value;

    /// <summary>
    /// Every key is a workspace ID and, with live money, no PayBill is listed for two workspaces. Safaricom's sandbox
    /// gives everyone the same test PayBills, so sharing is allowed there.
    /// </summary>
    public bool HasValidWorkspaces()
    {
        var ids = Workspaces.Keys.Select(key => Guid.TryParse(key, out var id) ? id : Guid.Empty).ToList();

        if (ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Count)
        {
            return false;
        }

        var shortCodes = Workspaces.Values
            .SelectMany(settings => new[] { settings.ShortCode.Trim(), settings.DirectPaymentShortCode.Trim() }
                .Where(code => code.Length > 0)
                .Distinct(StringComparer.Ordinal))
            .ToList();

        return !IsLive || shortCodes.Distinct(StringComparer.Ordinal).Count() == shortCodes.Count;
    }
}
