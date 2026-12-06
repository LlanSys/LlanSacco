using LS.Application.Features.IAM.ExternalSignIn.Commands;
using LS.Application.Features.IAM.ExternalSignIn.Contracts.Interfaces;
using LS.Application.Features.IAM.ExternalSignIn.Queries;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.IAM.ExternalSignIn.CommandHandlers;
using LS.Infrastructure.Features.IAM.ExternalSignIn.QueryHandlers;
using LS.Infrastructure.Features.IAM.ExternalSignIn.Services;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.ExternalSignIn;
using LS.SharedKernel.Features.IAM.ExternalSignIn.Dtos;
using LS.Tests.Integration.TestFixtures;
using MediatR;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace LS.Tests.Integration;

/// <summary>
/// Workspaces bind the Microsoft directories and Google domains their people come from. A binding link is single use,
/// expires and can be revoked; a directory belongs to one workspace at a time; the directory itself comes only from a
/// signed token, and for Microsoft must match the directory that granted admin consent. Ported from StarterTemplate.
/// </summary>
public sealed class SignInBindingTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IAsyncLifetime
{
    private const string Admin = "workspace-admin";
    private readonly Guid _alder = Guid.CreateVersion7();
    private readonly Guid _birch = Guid.CreateVersion7();
    private readonly string _databaseName = "bindings_" + Guid.CreateVersion7().ToString("N");
    private ServiceProvider? _provider;

    public async Task InitializeAsync()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddScoped<TenantHolder>();
        services.AddScoped<ICurrentTenantProvider>(sp => sp.GetRequiredService<TenantHolder>());
        services.AddSingleton<ICurrentActorProvider>(new FixedActorProvider(Admin));
        services.AddScoped(sp => new IamDBContext(
            Options(),
            sp.GetRequiredService<ICurrentTenantProvider>(),
            sp.GetRequiredService<ICurrentActorProvider>()));

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(Substitute.For<IPublisher>());

        foreach (var contract in typeof(IIamUnitOfWork).GetProperties().Select(property => property.PropertyType).Where(type => !type.IsGenericType))
        {
            var implementation = typeof(LS.Persistence.Features.IAM.IamUnitOfWork).Assembly.GetTypes()
                .Single(type => type.IsClass && !type.IsAbstract && contract.IsAssignableFrom(type));

            services.AddScoped(contract, sp => ActivatorUtilities.CreateInstance(sp, implementation));
        }

        services.AddScoped<IIamUnitOfWork, LS.Persistence.Features.IAM.IamUnitOfWork>();
        _provider = services.BuildServiceProvider();

        await using var scope = Scope(_alder);
        await scope.ServiceProvider.GetRequiredService<IamDBContext>().Database.EnsureCreatedAsync();
    }

    [Fact]
    public async Task AGoogleDomainIsBoundOnceAndTheLinkCannotBeUsedAgain()
    {
        var link = await RequestLinkAsync(_alder, ExternalSignInProviders.Google);

        Assert.Equal(ExternalSignInProviders.Google, (await InspectAsync(_alder, link.Ticket)).Data);
        Assert.False((await InspectAsync(_birch, link.Ticket)).IsSuccess);

        var bound = await CompleteAsync(_alder, link.Ticket, ExternalSignInProviders.Google, "Alder.Example", expected: null);
        Assert.True(bound.IsSuccess, bound.Message);

        Assert.True(await PolicyAsync(_alder, policy => policy.IsBoundAsync(ExternalSignInProviders.Google, "alder.example", default)));
        Assert.False(await PolicyAsync(_alder, policy => policy.IsBoundAsync(ExternalSignInProviders.Google, "other.example", default)));
        Assert.False(await PolicyAsync(_birch, policy => policy.HasBindingAsync(ExternalSignInProviders.Google, default)));

        // The link is spent.
        Assert.False((await InspectAsync(_alder, link.Ticket)).IsSuccess);
        Assert.False((await CompleteAsync(_alder, link.Ticket, ExternalSignInProviders.Google, "alder.example", null)).IsSuccess);

        var listing = await ListAsync(_alder);
        Assert.Equal("alder.example", Assert.Single(listing.Bindings).DirectoryLabel);
        Assert.Empty(listing.PendingRequests);
    }

    [Fact]
    public async Task ADirectoryBelongsToOneWorkspaceAndIsFreedWhenItsBindingIsRemoved()
    {
        var alderLink = await RequestLinkAsync(_alder, ExternalSignInProviders.Google);
        Assert.True((await CompleteAsync(_alder, alderLink.Ticket, ExternalSignInProviders.Google, "shared.example", null)).IsSuccess);

        var birchLink = await RequestLinkAsync(_birch, ExternalSignInProviders.Google);
        var taken = await CompleteAsync(_birch, birchLink.Ticket, ExternalSignInProviders.Google, "shared.example", null);
        Assert.False(taken.IsSuccess);
        Assert.Equal(CompleteSignInBinding.DirectoryTakenCode, taken.Error?.Code);
        Assert.DoesNotContain(_alder.ToString(), taken.Error!.Message, StringComparison.OrdinalIgnoreCase);

        var bindingId = Assert.Single((await ListAsync(_alder)).Bindings).Id;

        await using (var scope = Scope(_alder))
        {
            var remove = new RemoveSignInBinding(
                scope.ServiceProvider.GetRequiredService<IIamUnitOfWork>(),
                scope.ServiceProvider.GetRequiredService<ICurrentActorProvider>(),
                TimeProvider.System,
                NullLogger<RemoveSignInBinding>.Instance);

            Assert.True((await remove.Handle(new RemoveSignInBindingCommand(bindingId), default)).IsSuccess);
        }

        var secondTry = await RequestLinkAsync(_birch, ExternalSignInProviders.Google);
        Assert.True((await CompleteAsync(_birch, secondTry.Ticket, ExternalSignInProviders.Google, "shared.example", null)).IsSuccess);
        Assert.False(await PolicyAsync(_alder, policy => policy.IsBoundAsync(ExternalSignInProviders.Google, "shared.example", default)));
        Assert.True(await PolicyAsync(_birch, policy => policy.IsBoundAsync(ExternalSignInProviders.Google, "shared.example", default)));
    }

    [Fact]
    public async Task AMicrosoftDirectoryMustMatchTheDirectoryThatGrantedConsent()
    {
        var signed = Guid.CreateVersion7().ToString("D");
        var link = await RequestLinkAsync(_alder, ExternalSignInProviders.Microsoft);

        Assert.False((await CompleteAsync(_alder, link.Ticket, ExternalSignInProviders.Microsoft, signed, expected: null)).IsSuccess);
        Assert.False((await CompleteAsync(_alder, link.Ticket, ExternalSignInProviders.Microsoft, signed, Guid.CreateVersion7().ToString("D"))).IsSuccess);

        // A mismatch doesn't spend the link; the matching signed directory then binds.
        Assert.True((await CompleteAsync(_alder, link.Ticket, ExternalSignInProviders.Microsoft, signed, signed.ToUpperInvariant())).IsSuccess);
        Assert.True(await PolicyAsync(_alder, policy => policy.IsBoundAsync(ExternalSignInProviders.Microsoft, signed, default)));

        // A link for one provider never binds another.
        var googleLink = await RequestLinkAsync(_alder, ExternalSignInProviders.Google);
        Assert.False((await CompleteAsync(_alder, googleLink.Ticket, ExternalSignInProviders.Microsoft, signed, signed)).IsSuccess);
    }

    [Fact]
    public async Task ARevokedLinkCanNoLongerBind()
    {
        var link = await RequestLinkAsync(_alder, ExternalSignInProviders.Google);

        await using (var scope = Scope(_alder))
        {
            var revoke = new RevokeSignInBindingRequest(
                scope.ServiceProvider.GetRequiredService<IIamUnitOfWork>(),
                scope.ServiceProvider.GetRequiredService<ICurrentActorProvider>(),
                TimeProvider.System,
                NullLogger<RevokeSignInBindingRequest>.Instance);

            Assert.True((await revoke.Handle(new RevokeSignInBindingRequestCommand(link.RequestId), default)).IsSuccess);
        }

        Assert.False((await InspectAsync(_alder, link.Ticket)).IsSuccess);
        Assert.False((await CompleteAsync(_alder, link.Ticket, ExternalSignInProviders.Google, "revoked.example", null)).IsSuccess);
        Assert.Empty((await ListAsync(_alder)).PendingRequests);
    }

    public async Task DisposeAsync()
    {
        if (_provider is not null)
        {
            await using var scope = Scope(_alder);
            await scope.ServiceProvider.GetRequiredService<IamDBContext>().Database.EnsureDeletedAsync();
            await _provider.DisposeAsync();
        }
    }

    private async Task<(Guid RequestId, string Ticket)> RequestLinkAsync(Guid tenantId, string provider)
    {
        await using var scope = Scope(tenantId);
        var handler = new RequestSignInBinding(
            scope.ServiceProvider.GetRequiredService<IIamUnitOfWork>(),
            scope.ServiceProvider.GetRequiredService<ICurrentTenantProvider>(),
            scope.ServiceProvider.GetRequiredService<ICurrentActorProvider>(),
            Microsoft.Extensions.Options.Options.Create(new ExternalSignInSettings { PublicApiOrigin = "https://api.example.test" }),
            TimeProvider.System,
            NullLogger<RequestSignInBinding>.Instance);

        var response = await handler.Handle(new RequestSignInBindingCommand(provider), default);
        Assert.True(response.IsSuccess, response.Message);
        var link = new Uri(response.Data!.Link);
        Assert.StartsWith("https://api.example.test/api/v1/iam/auth/sso/bind", link.AbsoluteUri, StringComparison.Ordinal);
        var query = QueryHelpers.ParseQuery(link.Query);
        Assert.Equal(tenantId.ToString("D"), query["workspace"].ToString());
        return (response.Data.RequestId, query["ticket"].ToString());
    }

    private async Task<AppResponse<bool>> CompleteAsync(Guid tenantId, string ticket, string provider, string directory, string? expected)
    {
        await using var scope = Scope(tenantId);
        var handler = new CompleteSignInBinding(
            scope.ServiceProvider.GetRequiredService<IIamUnitOfWork>(),
            TimeProvider.System,
            NullLogger<CompleteSignInBinding>.Instance);

        return await handler.Handle(new CompleteSignInBindingCommand(ticket, provider, directory, directory.ToLowerInvariant(), expected), default);
    }

    private async Task<AppResponse<string>> InspectAsync(Guid tenantId, string ticket)
    {
        await using var scope = Scope(tenantId);
        return await new InspectSignInBindingRequest(scope.ServiceProvider.GetRequiredService<IIamUnitOfWork>(), TimeProvider.System)
            .Handle(new InspectSignInBindingRequestQuery(ticket), default);
    }

    private async Task<SignInBindingsResponse> ListAsync(Guid tenantId)
    {
        await using var scope = Scope(tenantId);
        var response = await new GetSignInBindings(scope.ServiceProvider.GetRequiredService<IIamUnitOfWork>(), TimeProvider.System)
            .Handle(new GetSignInBindingsQuery(), default);

        return response.Data!;
    }

    private async Task<bool> PolicyAsync(Guid tenantId, Func<ISignInDirectoryPolicy, Task<bool>> check)
    {
        await using var scope = Scope(tenantId);
        return await check(new SignInDirectoryPolicy(scope.ServiceProvider.GetRequiredService<IIamUnitOfWork>()));
    }

    private AsyncServiceScope Scope(Guid tenantId)
    {
        var scope = _provider!.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantHolder>().TenantId = tenantId;
        return scope;
    }

    private DbContextOptions<IamDBContext> Options()
    {
        return new DbContextOptionsBuilder<IamDBContext>()
            .UseNpgsql(new Npgsql.NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = _databaseName }.ConnectionString)
            .Options;
    }

    private sealed class TenantHolder : ICurrentTenantProvider
    {
        public Guid TenantId { get; set; }
    }

    private sealed class FixedActorProvider(string actorId) : ICurrentActorProvider
    {
        public string ActorId { get; } = actorId;
    }
}
