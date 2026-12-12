using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Features.IAM.Users.Security;
using LS.Persistence.Features.IAM.DataContext;

namespace LS.Tests.Architecture.Features.BoundaryProbe;

/// <summary>Deliberate uses of IAM internals, used to prove the IAM ownership rule detects them.</summary>
internal static class IamEntityProbe
{
    internal static string? UserName(AppUser user) => user.UserName;
}

/// <summary>Uses IAM persistence.</summary>
internal static class IamPersistenceProbe
{
    internal static object? Resolve(IServiceProvider services) => services.GetService(typeof(IamDBContext));
}

/// <summary>Uses IAM infrastructure.</summary>
internal static class IamInfrastructureProbe
{
    internal static object Create() => new AccountActivationTokenProviderOptions();
}
