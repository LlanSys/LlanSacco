using LS.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;

namespace LS.Tests.Unit.Infrastructure.Payments;

/// <summary>Each workspace has a PayBill of its own, read from configuration by workspace ID.</summary>
public sealed class MpesaPaymentSettingsTests
{
    private static readonly Guid First = Guid.CreateVersion7();
    private static readonly Guid Second = Guid.CreateVersion7();

    [Fact]
    public void Configuration_gives_each_workspace_its_own_paybill()
    {
        var settings = Bind(
            ($"Workspaces:{First}:ShortCode", "600001"),
            ($"Workspaces:{Second.ToString().ToUpperInvariant()}:ShortCode", "600002"),
            ($"Workspaces:{Second.ToString().ToUpperInvariant()}:C2BShortCode", "600003"));

        Assert.Equal("600001", settings.ForWorkspace(First)!.DirectPaymentShortCode);
        Assert.Equal("600002", settings.ForWorkspace(Second)!.ShortCode);
        Assert.Equal("600003", settings.ForWorkspace(Second)!.DirectPaymentShortCode);
        Assert.Null(settings.ForWorkspace(Guid.CreateVersion7()));
        Assert.True(settings.HasValidWorkspaces());
    }

    [Theory]
    [InlineData("Live", false)]
    [InlineData("Sandbox", true)]
    public void Only_the_sandbox_lets_two_workspaces_share_a_paybill(string environment, bool valid)
    {
        var settings = Bind(
            ("Environment", environment),
            ($"Workspaces:{First}:ShortCode", "600001"),
            ($"Workspaces:{Second}:ShortCode", "600002"),
            ($"Workspaces:{Second}:C2BShortCode", "600001"));

        Assert.Equal(valid, settings.HasValidWorkspaces());
    }

    [Fact]
    public void A_key_that_is_not_a_workspace_id_is_refused() =>
        Assert.False(Bind(("Workspaces:demo:ShortCode", "600001")).HasValidWorkspaces());

    [Fact]
    public void No_paybills_is_valid() => Assert.True(Bind().HasValidWorkspaces());

    private static MpesaPaymentSettings Bind(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(value => $"Mpesa:{value.Key}", value => (string?)value.Value, StringComparer.Ordinal))
            .Build()
            .GetSection("Mpesa")
            .Get<MpesaPaymentSettings>() ?? new MpesaPaymentSettings();
}
