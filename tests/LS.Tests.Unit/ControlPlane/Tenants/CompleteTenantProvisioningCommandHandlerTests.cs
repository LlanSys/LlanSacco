using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.ControlPlane.Tenants.Commands;
using LS.Domain.Features.ControlPlane.Contracts;
using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Common.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace LS.Tests.Unit.ControlPlane.Tenants;

public sealed class CompleteTenantProvisioningCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    private const string Connection = "Host=stamp;Database=ls;Username=lsadmin;Password=secret";
    private const string Origin = "https://ls1234-ui.example.azurecontainerapps.io";

    private readonly IControlPlaneUnitOfWork _unitOfWork = Substitute.For<IControlPlaneUnitOfWork>();
    private readonly IEncryptionService _encryption = Substitute.For<IEncryptionService>();
    private readonly FixedClock _clock = new(Now);
    private readonly DeploymentStamp _stamp = new()
    {
        Name = "Isolated",
        TargetResourceGroup = "rg-ls-isolated",
        IsolationTier = IsolationTier.Isolated,
        CreatedBy = "fixture"
    };

    public CompleteTenantProvisioningCommandHandlerTests()
    {
        _encryption.Encrypt(Arg.Any<string>()).Returns(call => "enc:" + call.Arg<string>());
        _encryption.Decrypt(Arg.Any<string>()).Returns(call => call.Arg<string>()["enc:".Length..]);
        _unitOfWork.DeploymentStampRepository.FindByIdAsync(_stamp.Id, Arg.Any<CancellationToken>()).Returns(_stamp);
    }

    [Fact]
    public async Task Successful_report_for_the_current_attempt_activates_the_tenant()
    {
        var (tenant, operationId) = ProvisioningTenant();

        var result = await Handle(Command(tenant, operationId));

        Assert.True(result.IsSuccess);
        Assert.Equal(TenantStatus.Active, tenant.Status);
        Assert.Equal("enc:" + Connection, tenant.DatabaseConnectionString);
        Assert.Equal("PostgreSql", tenant.DatabaseProvider);
        Assert.Equal(Origin, tenant.ClientOrigin);
        await _unitOfWork.Received(1).CompleteAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Report_for_a_different_attempt_is_rejected()
    {
        var (tenant, _) = ProvisioningTenant();

        var result = await Handle(Command(tenant, Guid.CreateVersion7()));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Conflict, result.Error!.Type);
        Assert.Equal(TenantStatus.Provisioning, tenant.Status);
        await _unitOfWork.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Report_without_an_attempt_is_rejected_even_for_a_legacy_tenant()
    {
        var tenant = NewTenant();
        tenant.Status = TenantStatus.Provisioning;
        _unitOfWork.TenantRepository.FindByIdAsync(tenant.Id, Arg.Any<CancellationToken>()).Returns(tenant);

        var result = await Handle(new CompleteTenantProvisioningCommand(tenant.Id, Connection, string.Empty, null, true, "PostgreSql", Origin));

        Assert.False(result.IsSuccess);
        Assert.Equal(TenantStatus.Provisioning, tenant.Status);
    }

    [Fact]
    public async Task Failure_report_marks_the_attempt_failed()
    {
        var (tenant, operationId) = ProvisioningTenant();

        var result = await Handle(new CompleteTenantProvisioningCommand(tenant.Id, string.Empty, string.Empty, operationId, Succeeded: false));

        Assert.True(result.IsSuccess);
        Assert.Equal(TenantStatus.ProvisioningFailed, tenant.Status);
        Assert.Null(tenant.DatabaseConnectionString);
    }

    [Fact]
    public async Task Report_after_the_deadline_is_rejected()
    {
        var (tenant, operationId) = ProvisioningTenant();
        _clock.Now = Now.AddHours(3);

        var result = await Handle(Command(tenant, operationId));

        Assert.False(result.IsSuccess);
        Assert.Equal(TenantStatus.Provisioning, tenant.Status);
        Assert.Null(tenant.DatabaseConnectionString);
    }

    [Fact]
    public async Task Repeating_a_successful_report_is_idempotent_but_a_new_destination_is_rejected()
    {
        var (tenant, operationId) = ProvisioningTenant();
        Assert.True((await Handle(Command(tenant, operationId))).IsSuccess);

        Assert.True((await Handle(Command(tenant, operationId))).IsSuccess);

        var moved = await Handle(Command(tenant, operationId) with { DatabaseConnectionString = "Host=elsewhere" });
        Assert.False(moved.IsSuccess);
        Assert.Equal("enc:" + Connection, tenant.DatabaseConnectionString);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("http://ls1234-ui.example.io")]
    [InlineData("https://ls1234-ui.example.io/path")]
    [InlineData("https://user@ls1234-ui.example.io")]
    [InlineData("https://ls1234-ui.example.io?q=1")]
    public async Task Successful_report_requires_an_https_client_origin(string? origin)
    {
        var (tenant, operationId) = ProvisioningTenant();

        var result = await Handle(Command(tenant, operationId) with { ClientOrigin = origin });

        Assert.False(result.IsSuccess);
        Assert.Equal(TenantStatus.Provisioning, tenant.Status);
    }

    [Fact]
    public async Task Report_for_another_database_provider_is_rejected()
    {
        var (tenant, operationId) = ProvisioningTenant();

        var result = await Handle(Command(tenant, operationId) with { DatabaseProvider = "SqlServer" });

        Assert.False(result.IsSuccess);
        Assert.Equal(TenantStatus.Provisioning, tenant.Status);
    }

    [Fact]
    public async Task Report_for_a_tenant_on_a_shared_stamp_is_rejected()
    {
        var (tenant, operationId) = ProvisioningTenant();
        _stamp.IsolationTier = IsolationTier.Pooled;

        var result = await Handle(Command(tenant, operationId));

        Assert.False(result.IsSuccess);
        Assert.Equal(TenantStatus.Provisioning, tenant.Status);
    }

    [Fact]
    public void Begin_provisioning_tracks_a_new_attempt_with_a_deadline()
    {
        var tenant = NewTenant();
        tenant.Status = TenantStatus.PendingProvisioning;

        var operationId = tenant.BeginProvisioning(Now, TimeSpan.FromHours(2));

        Assert.Equal(TenantStatus.Provisioning, tenant.Status);
        Assert.Equal(operationId, tenant.ProvisioningOperationId);
        Assert.Equal(Now.AddHours(2), tenant.ProvisioningDeadline);
        Assert.False(tenant.IsProvisioningExpired(Now.AddHours(2).AddTicks(-1)));
        Assert.True(tenant.IsProvisioningExpired(Now.AddHours(2)));
    }

    private Task<AppResponse<bool>> Handle(CompleteTenantProvisioningCommand command) =>
        new CompleteTenantProvisioningCommandHandler(
            _unitOfWork, _encryption, _clock, NullLogger<CompleteTenantProvisioningCommandHandler>.Instance)
            .Handle(command, CancellationToken.None);

    private static CompleteTenantProvisioningCommand Command(Tenant tenant, Guid operationId) =>
        new(tenant.Id, Connection, string.Empty, operationId, true, "PostgreSql", Origin);

    private (Tenant Tenant, Guid OperationId) ProvisioningTenant()
    {
        var tenant = NewTenant();
        tenant.Status = TenantStatus.PendingProvisioning;
        var operationId = tenant.BeginProvisioning(Now, TimeSpan.FromHours(2));
        _unitOfWork.TenantRepository.FindByIdAsync(tenant.Id, Arg.Any<CancellationToken>()).Returns(tenant);
        return (tenant, operationId);
    }

    private Tenant NewTenant() => new()
    {
        Identifier = "isolated-sacco",
        DisplayName = "Isolated Sacco",
        HostName = "isolated.example.com",
        CreatedBy = "fixture",
        DeploymentStampId = _stamp.Id
    };

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
