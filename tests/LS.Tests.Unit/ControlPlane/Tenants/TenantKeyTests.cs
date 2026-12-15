using LS.Application.Features.ControlPlane.Tenants.Commands;
using LS.Application.Features.ControlPlane.Tenants.Validators;
using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Domain.Shared;
using LS.SharedKernel.Features.ControlPlane.Tenants.Dtos;
using Xunit;

namespace LS.Tests.Unit.ControlPlane.Tenants;

/// <summary>
/// A tenant's identifier and host name are machine keys with one stored form, so database queries can compare them with
/// plain equality on every provider.
/// </summary>
public sealed class TenantKeyTests
{
    [Theory]
    [InlineData("acme", "acme")]
    [InlineData("Acme", "acme")]
    [InlineData("  ACME-East ", "acme-east")]
    public void Tenant_stores_its_identifier_trimmed_and_lowercase(string given, string stored)
    {
        var tenant = NewTenant(identifier: given);

        Assert.Equal(stored, tenant.Identifier);
    }

    [Theory]
    [InlineData("acme.example.com", "acme.example.com")]
    [InlineData("Acme.Example.COM", "acme.example.com")]
    [InlineData(" acme.example.com. ", "acme.example.com")]
    [InlineData("LOCALHOST", "localhost")]
    public void Tenant_stores_its_host_name_trimmed_lowercase_and_without_a_trailing_dot(string given, string stored)
    {
        var tenant = NewTenant(hostName: given);

        Assert.Equal(stored, tenant.HostName);
    }

    [Fact]
    public void Changing_a_tenant_host_name_also_normalizes_it()
    {
        var tenant = NewTenant();

        tenant.HostName = "Shop.Example.com.";

        Assert.Equal("shop.example.com", tenant.HostName);
    }

    [Theory]
    [InlineData("localhost")]
    [InlineData("acme.example.com")]
    [InlineData("Acme.Example.com.")]
    [InlineData("xn--bcher-kva.example")]
    [InlineData("a-1.b-2.example")]
    public void Ascii_dns_names_are_valid_host_names(string hostName)
    {
        Assert.True(TenantKeys.IsValidHostName(hostName));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".")]
    [InlineData("acme..example.com")]
    [InlineData("-acme.example.com")]
    [InlineData("acme-.example.com")]
    [InlineData("acme example.com")]
    [InlineData("acme.example.com:8080")]
    [InlineData("acme_shop.example.com")]
    [InlineData("bücher.example")]
    [InlineData("ACME.EXAMPLS.COİ")]
    public void Other_text_is_not_a_valid_host_name(string? hostName)
    {
        Assert.False(TenantKeys.IsValidHostName(hostName));
    }

    [Fact]
    public void A_host_name_label_may_not_exceed_63_characters()
    {
        Assert.True(TenantKeys.IsValidHostName(new string('a', 63) + ".example"));
        Assert.False(TenantKeys.IsValidHostName(new string('a', 64) + ".example"));
    }

    [Theory]
    [InlineData("Acme.Example.com", true)]
    [InlineData("bücher.example", false)]
    [InlineData("acme example.com", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void Create_validator_accepts_only_ascii_host_names(string hostName, bool valid)
    {
        var command = new CreateTenantCommand(new CreateTenantRequest
        {
            DisplayName = "Acme",
            Identifier = "acme",
            DeploymentStampId = Guid.CreateVersion7(),
            SubscriptionTier = "Free",
            HostName = hostName
        });

        var result = new CreateTenantCommandValidator().Validate(command);

        Assert.Equal(valid, result.IsValid);
    }

    [Theory]
    [InlineData("Acme.Example.com", true)]
    [InlineData("bücher.example", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void Update_validator_accepts_only_ascii_host_names(string hostName, bool valid)
    {
        var command = new UpdateTenantCommand(Guid.CreateVersion7(), new UpdateTenantRequest
        {
            DisplayName = "Acme",
            SubscriptionTier = "Free",
            HostName = hostName
        });

        var result = new UpdateTenantCommandValidator().Validate(command);

        Assert.Equal(valid, result.IsValid);
    }

    [Theory]
    [InlineData("Core", "core")]
    [InlineData(" BANKING ", "banking")]
    [InlineData("hr", "hr")]
    public void Tenant_module_stores_its_key_trimmed_and_lowercase(string given, string stored)
    {
        var module = new TenantModule { ModuleKey = given, CreatedBy = "test" };

        Assert.Equal(stored, module.ModuleKey);
    }

    [Theory]
    [InlineData("Banking", true)]
    [InlineData(" banking ", true)]
    [InlineData("check-off", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("check off", false)]
    [InlineData("bánking", false)]
    public void Add_module_validator_accepts_only_ascii_keys(string moduleKey, bool valid)
    {
        var command = new AddTenantModuleCommand(Guid.CreateVersion7(), new AddTenantModuleRequest { ModuleKey = moduleKey });

        Assert.Equal(valid, new AddTenantModuleCommandValidator().Validate(command).IsValid);
    }

    private static Tenant NewTenant(string identifier = "acme", string hostName = "acme.example.com") => new()
    {
        Identifier = identifier,
        DisplayName = "Acme",
        HostName = hostName,
        CreatedBy = "test"
    };
}
