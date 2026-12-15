using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.Shared.Branches.Commands;

/// <summary>Checks shared by every change to a staff user's branches.</summary>
internal static class StaffAssignmentGuard
{
    public static async Task<AppError?> CheckAsync(
        IStaffUserDirectory staffUsers, string userId, string actorId, CancellationToken cancellationToken)
    {
        // Branch scope decides which journals someone may approve, so nobody sets their own.
        if (string.Equals(userId, actorId, StringComparison.OrdinalIgnoreCase))
        {
            return AppError.Forbidden("You cannot change your own branch assignments.");
        }

        if (!await staffUsers.IsStaffUserAsync(userId, cancellationToken).ConfigureAwait(false))
        {
            return AppError.NotFound("Staff user not found.");
        }

        return null;
    }
}
