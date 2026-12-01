using LS.Application.Features.HR.Employees.Contracts.Dtos;
using LS.SharedKernel.Extensions;
using LS.Application.Features.IAM.Users.Mappings;
using LS.Application.Features.Shared.EmailTemplates.Mappings;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.HR.Employees.Contracts.Interfaces;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Features.IAM.Users.Enums;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.HR.Employees.Dtos;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

internal sealed class LinkEmployeeToExistingUser(
    IEmployeeAccountDirectory employees,
    UserManager<AppUser> userManager)
    : IRequestHandler<LinkEmployeeToExistingUserCommand, AppResponse<EmployeeResponse>>
{
    public async Task<AppResponse<EmployeeResponse>> Handle(LinkEmployeeToExistingUserCommand command, CancellationToken ct)
    {
        var existingUser = await userManager.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.NationalId == command.NationalId, ct)
            .ConfigureAwait(false);

        if (existingUser is null)
        {
            return AppResponses.Failure<EmployeeResponse>("No existing user found with this National ID. Use CreateEmployee instead.");
        }

        if (existingUser.EmployeeId.HasValue)
        {
            return AppResponses.Failure<EmployeeResponse>("This user already has an employee record linked.");
        }

        var employee = await employees.CreateForExistingUserAsync(
            new NewLinkedEmployee(command.EmployeeDetails, command.NationalId, existingUser.FirstName, existingUser.LastName, command.CreatedBy),
            async employeeId =>
            {
                existingUser.LinkToEmployee(employeeId);

                await userManager.UpdateAsync(existingUser).ConfigureAwait(false);
                await userManager.AddToRoleAsync(existingUser, Roles.Employee.ToDisplayString()).ConfigureAwait(false);
            },
            ct).ConfigureAwait(false);

        return AppResponses.Success("Employee record created and linked to existing user.",
            employee);
    }
}
