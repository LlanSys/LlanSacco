using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.IAM.DataContext;
using Microsoft.EntityFrameworkCore;

namespace LS.Infrastructure.Features.IAM.Users.Contracts.Implementations;

internal sealed class StaffUserDirectory(IamDBContext context, ICurrentTenantProvider tenant) : IStaffUserDirectory
{
    public Task<bool> IsStaffUserAsync(string userId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        // The context's tenant filter keeps this to the current workspace.
        return context.Users
            .AsNoTracking()
            .AnyAsync(user => user.Id == userId && user.MemberId == null && !user.IsDeleted, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, string>> GetNamesAsync(
        IReadOnlyCollection<string> userIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userIds);

        if (userIds.Count == 0)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        var tenantId = tenant.TenantId;

        // The context's filter also hides deleted accounts, so it is replaced here by the workspace check alone.
        var users = await context.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(user => user.TenantId == tenantId && userIds.Contains(user.Id))
            .Select(user => new { user.Id, user.FirstName, user.LastName })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return users
            .Select(user => (user.Id, Name: $"{user.FirstName} {user.LastName}".Trim()))
            .Where(user => user.Name.Length > 0)
            .ToDictionary(user => user.Id, user => user.Name, StringComparer.Ordinal);
    }
}
