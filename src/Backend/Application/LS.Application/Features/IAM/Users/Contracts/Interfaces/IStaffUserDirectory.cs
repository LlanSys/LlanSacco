namespace LS.Application.Features.IAM.Users.Contracts.Interfaces;

/// <summary>IAM-owned reads about staff accounts for other contexts, which never touch IAM persistence.</summary>
public interface IStaffUserDirectory
{
    /// <summary>
    /// Whether <paramref name="userId"/> is a staff account (no member link) of the current workspace that has not been
    /// deleted. Deactivated accounts count, so their history stays readable.
    /// </summary>
    Task<bool> IsStaffUserAsync(string userId, CancellationToken cancellationToken);

    /// <summary>
    /// Names the accounts of the current workspace among <paramref name="userIds"/>, deleted ones included, so a history
    /// keeps naming who acted. An unknown ID is left out.
    /// </summary>
    Task<IReadOnlyDictionary<string, string>> GetNamesAsync(IReadOnlyCollection<string> userIds, CancellationToken cancellationToken);
}
