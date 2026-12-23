using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Features.IAM.Users.Security;
using LS.Persistence.Features.IAM.DataContext;

namespace LS.Infrastructure.Features.IAM.Users.Contracts.Implementations;

internal sealed class StaffPermissions(IamDBContext context, ICurrentTenantProvider tenant) : IStaffPermissions
{
    public async Task<bool> HasPermissionAsync(string userId, string permissionKey, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(permissionKey);

        var account = LiveAuthority.UsableAccounts(context, tenant.TenantId)
            .Where(user => user.Id == userId && user.MemberId == null)
            .Select(user => user.Id);

        var permissions = await LiveAuthority.GetPermissionsAsync(context, tenant.TenantId, account, cancellationToken).ConfigureAwait(false);
        return permissions.TryGetValue(userId, out var held) && held.Contains(permissionKey);
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlySet<string>>> GetHoldersAsync(
        IReadOnlyCollection<string> permissionKeys, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(permissionKeys);

        var staff = LiveAuthority.UsableAccounts(context, tenant.TenantId).Where(user => user.MemberId == null).Select(user => user.Id);
        var permissions = await LiveAuthority.GetPermissionsAsync(context, tenant.TenantId, staff, cancellationToken).ConfigureAwait(false);

        return permissions
            .Select(user => (user.Key, Held: user.Value.Intersect(permissionKeys, StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase)))
            .Where(user => user.Held.Count > 0)
            .ToDictionary(user => user.Key, IReadOnlySet<string> (user) => user.Held, StringComparer.OrdinalIgnoreCase);
    }
}
