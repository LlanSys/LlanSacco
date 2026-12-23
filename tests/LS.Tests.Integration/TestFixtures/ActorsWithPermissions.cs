using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Tests.Integration.TestFixtures;

/// <summary>
/// Who holds which permission, for tests that wire services by hand without IAM. Anyone not listed is a standard journal
/// approver. The real reads are covered by StaffPermissionsTests_PostgreSql.
/// </summary>
internal sealed class ActorsWithPermissions : IActorPermissions
{
    private static readonly HashSet<string> StandardApprover = new(["transactions.approve"], StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, IReadOnlySet<string>> _held = new(StringComparer.OrdinalIgnoreCase);

    public static IServiceCollection Register(IServiceCollection services) =>
        services.AddSingleton<IActorPermissions>(new ActorsWithPermissions());

    public ActorsWithPermissions With(string actorId, params string[] permissions)
    {
        _held[actorId] = permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return this;
    }

    public Task<bool> HasPermissionAsync(string actorId, string permissionKey, CancellationToken cancellationToken) =>
        Task.FromResult(_held.GetValueOrDefault(actorId, StandardApprover).Contains(permissionKey));

    public Task<IReadOnlyDictionary<string, IReadOnlySet<string>>> GetHoldersAsync(
        IReadOnlyCollection<string> permissionKeys, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, IReadOnlySet<string>>>(_held
            .Where(actor => actor.Value.Overlaps(permissionKeys))
            .ToDictionary(actor => actor.Key, actor => actor.Value, StringComparer.OrdinalIgnoreCase));
}
