using System.Security.Claims;
using LS.Api.Common.Authorization;
using LS.Api.Middleware;
using LS.Tests.Unit.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Tests.Unit.Api.Middleware;

public sealed class ModuleAvailabilityMiddlewareTests
{
    private readonly FixedModulePolicy _policy = new(["core", "membership"]);

    [Theory]
    [InlineData("membership", true, true)]
    [InlineData("loans", true, false)]
    // Provider callbacks have no session and must still be recorded.
    [InlineData("loans", false, true)]
    [InlineData(null, true, true)]
    public async Task A_signed_in_request_reaches_only_modules_the_workspace_can_use(string? module, bool signedIn, bool reaches)
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var context = new DefaultHttpContext
        {
            RequestServices = services,
            User = new ClaimsPrincipal(new ClaimsIdentity([], signedIn ? "test" : null))
        };
        var metadata = module is null ? new EndpointMetadataCollection() : new EndpointMetadataCollection(new RequireModuleAttribute(module));
        context.SetEndpoint(new Endpoint(null, metadata, "test"));
        var reached = false;

        await new ModuleAvailabilityMiddleware(_ =>
        {
            reached = true;
            return Task.CompletedTask;
        }).InvokeAsync(context, _policy);

        Assert.Equal(reaches, reached);
        Assert.Equal(reaches ? StatusCodes.Status200OK : StatusCodes.Status403Forbidden, context.Response.StatusCode);
    }
}
