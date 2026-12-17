namespace LS.Api.Common.Authorization;

/// <summary>
/// The module a controller or action belongs to. <c>ModuleAvailabilityMiddleware</c> refuses signed-in requests from a
/// workspace that cannot use it, including requests that need no permission, such as member self-service.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireModuleAttribute(string moduleKey) : Attribute
{
    public string ModuleKey { get; } = moduleKey;
}
