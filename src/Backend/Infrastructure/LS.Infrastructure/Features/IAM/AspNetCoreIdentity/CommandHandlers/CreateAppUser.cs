using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.HR.Employees.Contracts.Dtos;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.HR.Employees.Mappings;
using LS.Application.Features.IAM.Users.Mappings;
using LS.Application.Features.Shared.EmailTemplates.Mappings;
using LS.Application.Features.HR.Employees.Contracts.Interfaces;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Features.HR.Employees.Enums;
using LS.Domain.Features.IAM.Users.Enums;
using LS.Infrastructure.Logging;
using LS.Infrastructure.Features.IAM.Authorization;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

internal sealed class CreateAppUser(
    UserManager<AppUser> userManager,
    IEmployeeAccountDirectory employees,
    IEffectiveModulePolicy modules,
    IMemberDirectory members,
    IIamUnitOfWork iamUnitOfWork,
    ICurrentTenantProvider tenantProvider,
    ICurrentActorProvider actorProvider,
    IamDelegation delegation,
    ILogger<CreateAppUser> logger) : IRequestHandler<CreateAppUserCommand, AppResponse<AppUserResponse>>
{
    public async Task<AppResponse<AppUserResponse>> Handle(CreateAppUserCommand command, CancellationToken ct)
    {
        var req = command.Request;
        AppUser? createdUser = null;

        if (!await delegation.CanChangeRolesAsync([], req.Roles ?? [], ct).ConfigureAwait(false))
        {
            return AppResponses.Failure<AppUserResponse>(AppError.Forbidden(DelegationMessages.Roles));
        }

        try
        {
            var result = await iamUnitOfWork.ExecuteInTransactionWithRetryAsync(
                async () =>
                {
                    ct.ThrowIfCancellationRequested();

                    if (req.EmployeeId.HasValue && req.MemberId.HasValue)
                    {
                        return AppResponses.Failure<AppUserResponse>("A user account can be linked to either an employee or a member, not both.");
                    }

                    if ((req.EmployeeId.HasValue || req.MemberId.HasValue)
                        && !(await modules.GetAsync(ct).ConfigureAwait(false)).Modules.Contains(req.EmployeeId.HasValue ? "hr" : "membership"))
                    {
                        return AppResponses.Failure<AppUserResponse>(AppError.Forbidden(req.EmployeeId.HasValue
                            ? "HR and payroll is not enabled for your workspace, so an account can't be linked to an employee."
                            : "Membership is not enabled for your workspace, so an account can't be linked to a member."));
                    }

                    EmployeeAccountProfile? employee = null;

                    if (req.EmployeeId.HasValue)
                    {
                        employee = await employees.FindAsync(req.EmployeeId.Value, ct).ConfigureAwait(false);

                        if (employee is null)
                        {
                            return AppResponses.Failure<AppUserResponse>("The specified employee does not exist or has been deactivated.");
                        }

                        var alreadyLinked = await userManager.Users
                            .AsNoTracking()
                            .AnyAsync(u => u.EmployeeId == req.EmployeeId.Value, ct)
                            .ConfigureAwait(false);

                        if (alreadyLinked)
                        {
                            return AppResponses.Conflict<AppUserResponse>("A user account already exists for this employee.");
                        }
                    }

                    if (req.MemberId is Guid memberId)
                    {
                        var tenantId = tenantProvider.TenantId;

                        if (!await members.ExistsInTenantAsync(memberId, tenantId, ct).ConfigureAwait(false))
                        {
                            return AppResponses.NotFound<AppUserResponse>("The specified member does not exist.");
                        }

                        var alreadyLinked = await userManager.Users
                            .AsNoTracking()
                            .AnyAsync(u => u.MemberId == req.MemberId.Value, ct)
                            .ConfigureAwait(false);

                        if (alreadyLinked)
                        {
                            return AppResponses.Conflict<AppUserResponse>("A user account already exists for this member.");
                        }
                    }

                    var emailOrUsernameExists = await userManager.Users
                        .AsNoTracking()
                        .AnyAsync(u => u.UserName == req.Username || u.Email == req.Email, ct)
                        .ConfigureAwait(false);

                    if (emailOrUsernameExists)
                    {
                        return AppResponses.Conflict<AppUserResponse>("An account with this username or email already exists.");
                    }

                    var appUser = employee is not null
                        ? AppUser.CreateForEmployee(
                            tenantProvider.TenantId,
                            employee.Id,
                            req.Username,
                            employee.FirstName,
                            employee.LastName,
                            employee.Email,
                            employee.PhoneNumber,
                            req.IdNumber ?? employee.IdNumber,
                            createdBy: actorProvider.ActorId)
                        : req.MemberId.HasValue
                            ? AppUser.CreateForMember(
                                tenantProvider.TenantId,
                                req.MemberId.Value,
                                req.Username,
                                req.FirstName,
                                req.LastName,
                                req.Email,
                                req.PhoneNumber ?? string.Empty,
                                req.IdNumber ?? string.Empty,
                                createdBy: actorProvider.ActorId)
                            : AppUser.Create(
                                tenantProvider.TenantId,
                                employeeId: null,
                                req.Username,
                                req.FirstName,
                                req.LastName,
                                req.Email,
                                req.PhoneNumber ?? string.Empty,
                                createdBy: actorProvider.ActorId);

                    appUser.SetIdentityProfile(
                        req.IdNumber ?? appUser.NationalId,
                        Enum.TryParse<Gender>(req.Gender, true, out var g) ? g : Gender.Other);

                    // The administrator chose this password, so the user must replace it on first sign-in
                    // (enforced by PasswordChangeEnforcementMiddleware through the pwd_change_required claim).
                    appUser.RequirePasswordChange = true;

                    var identityResult = await userManager
                        .CreateAsync(appUser, req.Password)
                        .ConfigureAwait(false);

                    if (!identityResult.Succeeded)
                    {
                        var error = identityResult.Errors.First().Description;
                        ServiceLogDefinitions.LogAppUserCreationWarning(logger, error);
                        return AppResponses.Failure<AppUserResponse>(error);
                    }

                    if (req.Roles?.Any() == true)
                    {
                        var roleResult = await userManager
                            .AddToRolesAsync(appUser, req.Roles)
                            .ConfigureAwait(false);

                        if (!roleResult.Succeeded)
                        {
                            return AppResponses.Failure<AppUserResponse>(AppError.BusinessRule("The requested roles could not be assigned."));
                        }
                    }

                    var profile = AppUserProfile.Create(
                        appUser.Id,
                        appUser.PhoneNumber,
                        appUser.PhoneNumber,
                        appUser.Email,
                        actorProvider.ActorId);

                    await iamUnitOfWork.AppUserProfileRepository
                        .CreateOrUpdateAsync(appUser.Id, profile, ct)
                        .ConfigureAwait(false);

                    appUser.RaiseAppUserCreatedEvent();
                    createdUser = appUser;
                    return AppResponses.Success("User created successfully.", appUser.ToAppUserResponse());

                },
                cancellationToken: ct,
                shouldCommit: response => response.IsSuccess)
                .ConfigureAwait(false);

            if (result.IsSuccess)
            {
                ServiceLogDefinitions.LogAppUserCreated(logger, createdUser!.Id);
            }
            return result;
        }
        catch (Exception ex)
        {
            ServiceLogDefinitions.LogAppUserCreationFailed(logger, ex);

            throw;
        }
    }
}
