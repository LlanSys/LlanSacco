using System.Security.Claims;
using LS.Application.Features.ControlPlane.Tenants.Contracts;
using LS.SharedKernel.Features.ControlPlane;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.IAM.Provisioning;
using LS.Infrastructure.Logging;
using LS.SharedKernel.Features.IAM.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LS.Infrastructure.Features.IAM.Users.Seeding;

internal sealed class DevelopmentIdentitySeeder(
    TenantRoleProvisioner roleProvisioner,
    IWorkspaceAdministratorAccess administratorAccess,
    UserManager<AppUser> userManager,
    IOptions<DevelopmentSeedSettings> options,
    ILogger<DevelopmentIdentitySeeder> logger)
{
    private const string BootstrapSeedActorId = "00000000-0000-0000-0000-000000000001";

    private readonly DevelopmentSeedSettings _settings = options.Value;
    private static readonly Guid SystemAdministratorEmployeeId = new("0194f800-0000-7000-8000-000000000001");
    private static readonly Guid FinanceClerkEmployeeId = new("0194f800-0000-7000-8000-000000000002");
    private static readonly Guid ItAdministratorEmployeeId = new("0194f800-0000-7000-8000-000000000003");

    private static readonly DevelopmentEmployeeUser[] DevelopmentEmployeeUsers =
    [
        new(SystemAdministratorEmployeeId, "sysadmin@llansacco.local", "Zawadi", "Mutiso", "92000001", "+254700920001", IsBootstrapAdmin: true),
        new(FinanceClerkEmployeeId, "juma.barasa@jamii.example", "Juma", "Barasa", "92000002", "+254700920002", IsBootstrapAdmin: false),
        new(ItAdministratorEmployeeId, "rehema.wafula@jamii.example", "Rehema", "Wafula", "92000003", "+254700920003", IsBootstrapAdmin: false),
    ];

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (!_settings.Enabled)
        {
            return;
        }

        try
        {
            await roleProvisioner.EnsureDefaultRolesAsync(_settings.TenantId, BootstrapSeedActorId, cancellationToken).ConfigureAwait(false);
            await administratorAccess.GrantAvailableAsync(_settings.TenantId, cancellationToken).ConfigureAwait(false);
            await SeedDevelopmentEmployeeUsersAsync(cancellationToken).ConfigureAwait(false);
            await RemoveStaleDevelopmentUsersAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            ServiceLogDefinitions.LogDevelopmentIdentitySeedError(logger, ex);
            throw;
        }
    }

    private async Task SeedDevelopmentEmployeeUsersAsync(CancellationToken cancellationToken)
    {
        string? bootstrapAdminUserId = null;

        foreach (var employeeUser in DevelopmentEmployeeUsers)
        {
            var user = await userManager.Users
                .IgnoreQueryFilters()
                .SingleOrDefaultAsync(
                    existing => existing.EmployeeId == employeeUser.EmployeeId || existing.Email == employeeUser.Email,
                    cancellationToken)
                .ConfigureAwait(false);

            var createdNewUser = user is null;

            if (createdNewUser)
            {
                user = AppUser.CreateForEmployee(
                    _settings.TenantId,
                    employeeUser.EmployeeId,
                    employeeUser.Email,
                    employeeUser.FirstName,
                    employeeUser.LastName,
                    employeeUser.Email,
                    employeeUser.PhoneNumber,
                    employeeUser.NationalId,
                    bootstrapAdminUserId ?? BootstrapSeedActorId);
            }

            user = user ?? throw new InvalidOperationException($"Failed to resolve development user '{employeeUser.Email}'.");

            if (employeeUser.IsBootstrapAdmin)
            {
                bootstrapAdminUserId = user.Id;
            }

            var seedActorId = employeeUser.IsBootstrapAdmin
                ? user.Id
                : bootstrapAdminUserId ?? BootstrapSeedActorId;

            ApplyDevelopmentUserState(user, employeeUser, _settings.TenantId, seedActorId, createdNewUser);

            if (createdNewUser)
            {
                var createResult = await userManager.CreateAsync(user, _settings.AdminPassword).ConfigureAwait(false);

                if (!createResult.Succeeded)
                {
                    throw new InvalidOperationException($"Failed to seed development user '{employeeUser.Email}': {FormatErrors(createResult)}");
                }
            }
            else
            {
                var updateResult = await userManager.UpdateAsync(user).ConfigureAwait(false);

                if (!updateResult.Succeeded)
                {
                    throw new InvalidOperationException($"Failed to update development user '{employeeUser.Email}': {FormatErrors(updateResult)}");
                }

                if (employeeUser.IsBootstrapAdmin && _settings.ResetExistingAdminPassword)
                {
                    await ResetExistingAdminPasswordAsync(user).ConfigureAwait(false);
                }
            }

            if (employeeUser.IsBootstrapAdmin)
            {
                await EnsureAdminRoleAsync(user).ConfigureAwait(false);
                await EnsurePlatformPermissionsAsync(user).ConfigureAwait(false);
                ServiceLogDefinitions.LogDevelopmentAdminSeeded(logger, user.Email ?? employeeUser.Email);
            }
        }
    }

    private async Task ResetExistingAdminPasswordAsync(AppUser user)
    {
        if (await userManager.IsLockedOutAsync(user).ConfigureAwait(false))
        {
            await userManager.SetLockoutEndDateAsync(user, null).ConfigureAwait(false);
        }

        await userManager.ResetAccessFailedCountAsync(user).ConfigureAwait(false);

        var resetToken = await userManager.GeneratePasswordResetTokenAsync(user).ConfigureAwait(false);
        var resetResult = await userManager.ResetPasswordAsync(user, resetToken, _settings.AdminPassword).ConfigureAwait(false);

        if (!resetResult.Succeeded)
        {
            throw new InvalidOperationException($"Failed to reset development admin password: {FormatErrors(resetResult)}");
        }
    }

    private static void ApplyDevelopmentUserState(
        AppUser user,
        DevelopmentEmployeeUser employeeUser,
        Guid tenantId,
        string seedActorId,
        bool createdNewUser)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(seedActorId);

        var now = DateTimeOffset.UtcNow;

        user.TenantId = tenantId;
        user.EmployeeId = employeeUser.EmployeeId;
        user.MemberId = null;
        user.UserName = employeeUser.Email;
        user.Email = employeeUser.Email;
        user.FirstName = employeeUser.FirstName;
        user.LastName = employeeUser.LastName;
        user.NationalId = employeeUser.NationalId;
        user.PhoneNumber = employeeUser.PhoneNumber;
        user.EmailConfirmed = true;
        user.PhoneNumberConfirmed = true;
        user.IsDeleted = false;
        user.DeletedAt = null;
        user.DeletedBy = null;

        user.CreatedBy = employeeUser.IsBootstrapAdmin ? user.Id : seedActorId;

        if (createdNewUser)
        {
            user.IsActive = employeeUser.IsBootstrapAdmin;
            user.RequirePasswordChange = !employeeUser.IsBootstrapAdmin;
            user.ActivatedAt = employeeUser.IsBootstrapAdmin ? now : null;
            user.ActivatedBy = employeeUser.IsBootstrapAdmin ? user.Id : null;
            user.DeactivatedAt = employeeUser.IsBootstrapAdmin ? null : now;
            user.DeactivatedBy = employeeUser.IsBootstrapAdmin ? null : seedActorId;
            user.DeactivationReason = employeeUser.IsBootstrapAdmin
                ? null
                : "Seeded inactive so Grant Access can be tested.";
        }
        else
        {
            NormalizeDevelopmentLifecycle(user, employeeUser, seedActorId);
        }

        user.UpdatedAt = now;
        user.UpdatedBy = seedActorId;
    }

    private static void NormalizeDevelopmentLifecycle(
        AppUser user,
        DevelopmentEmployeeUser employeeUser,
        string seedActorId)
    {
        if (user.IsActive)
        {
            user.DeactivatedAt = null;
            user.DeactivatedBy = null;
            user.DeactivationReason = null;
            user.ActivatedBy = user.ActivatedBy == "DevelopmentSeed"
                ? seedActorId
                : user.ActivatedBy;

            return;
        }

        user.DeactivatedBy = user.DeactivatedBy == "DevelopmentSeed"
            ? seedActorId
            : user.DeactivatedBy;

        if (!employeeUser.IsBootstrapAdmin || !string.IsNullOrWhiteSpace(user.DeactivatedBy))
        {
            return;
        }

        user.DeactivatedBy = seedActorId;
    }

    // The bootstrap admin belongs to the host tenant and operates the platform, so it holds every platform
    // permission directly (platform permissions are never granted through shared roles).
    private async Task EnsurePlatformPermissionsAsync(AppUser user)
    {
        var held = (await userManager.GetClaimsAsync(user).ConfigureAwait(false))
            .Where(static claim => claim.Type == PlatformAccess.PermissionClaim)
            .Select(static claim => claim.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = PlatformPermissions.All
            .Where(permission => !held.Contains(permission))
            .Select(static permission => new Claim(PlatformAccess.PermissionClaim, permission))
            .ToList();

        if (missing.Count == 0)
        {
            return;
        }

        var result = await userManager.AddClaimsAsync(user, missing).ConfigureAwait(false);

        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Failed to grant development admin platform permissions: {FormatErrors(result)}");
        }
    }

    private async Task EnsureAdminRoleAsync(AppUser user)
    {
        var adminRole = RoleAccessRules.TenantAdministratorRole;

        if (await userManager.IsInRoleAsync(user, adminRole).ConfigureAwait(false))
        {
            return;
        }

        var addRoleResult = await userManager.AddToRoleAsync(user, adminRole).ConfigureAwait(false);

        if (!addRoleResult.Succeeded)
        {
            throw new InvalidOperationException($"Failed to assign development admin role: {FormatErrors(addRoleResult)}");
        }
    }

    private async Task RemoveStaleDevelopmentUsersAsync(CancellationToken cancellationToken)
    {
        var retainedEmails = DevelopmentEmployeeUsers
            .Select(static user => user.Email)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var retainedEmployeeIds = DevelopmentEmployeeUsers
            .Select(static user => user.EmployeeId)
            .ToHashSet();

        var staleUsers = await userManager.Users
            .IgnoreQueryFilters()
            .Where(user =>
                (user.Email != null && !retainedEmails.Contains(user.Email) && user.Email.EndsWith("@llansacco.local")) ||
                user.Email == "admin@llansacco.local" ||
                (user.EmployeeId.HasValue && !retainedEmployeeIds.Contains(user.EmployeeId.Value)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var staleUser in staleUsers)
        {
            var deleteResult = await userManager.DeleteAsync(staleUser).ConfigureAwait(false);

            if (!deleteResult.Succeeded)
            {
                throw new InvalidOperationException($"Failed to remove stale development user '{staleUser.Email}': {FormatErrors(deleteResult)}");
            }
        }
    }

    internal static IReadOnlyList<string> GetSeededEmailsForIntegrationTests()
        => [.. DevelopmentEmployeeUsers.Select(static user => user.Email)];

    internal string GetSeededPasswordForIntegrationTests()
        => _settings.AdminPassword;

    private static string FormatErrors(IdentityResult result)
        => string.Join("; ", result.Errors.Select(error => $"{error.Code}: {error.Description}"));

    private sealed record DevelopmentEmployeeUser(
        Guid EmployeeId,
        string Email,
        string FirstName,
        string LastName,
        string NationalId,
        string PhoneNumber,
        bool IsBootstrapAdmin);
}
