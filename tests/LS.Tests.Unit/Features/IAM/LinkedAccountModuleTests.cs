using LS.Application.Features.HR.Employees.Contracts.Dtos;
using LS.Application.Features.HR.Employees.Contracts.Interfaces;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;
using LS.Infrastructure.Features.IAM.Authorization;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.Tests.Unit.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace LS.Tests.Unit.Features.IAM;

/// <summary>An account can be linked to an employee or a member only while the workspace uses that module.</summary>
public sealed class LinkedAccountModuleTests
{
    private readonly IEmployeeAccountDirectory _employees = Substitute.For<IEmployeeAccountDirectory>();
    private readonly IMemberDirectory _members = Substitute.For<IMemberDirectory>();

    [Theory]
    [InlineData(true, "membership", "HR and payroll is not enabled")]
    [InlineData(false, "hr", "Membership is not enabled")]
    public async Task A_link_into_a_module_that_is_off_is_refused_before_its_records_are_read(bool employee, string enabled, string reason)
    {
        var result = await CreateAsync(employee, enabled);

        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
        Assert.Contains(reason, result.Error!.Message, StringComparison.Ordinal);
        Assert.Empty(_employees.ReceivedCalls());
        Assert.Empty(_members.ReceivedCalls());
    }

    [Theory]
    [InlineData(true, "hr")]
    [InlineData(false, "membership")]
    public async Task With_its_module_on_the_record_is_looked_up(bool employee, string enabled)
    {
        _employees.FindAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((EmployeeAccountProfile?)null);

        // Neither record exists, so the next check refuses it.
        Assert.False((await CreateAsync(employee, enabled)).IsSuccess);
        Assert.Single(employee ? _employees.ReceivedCalls() : _members.ReceivedCalls());
    }

    private async Task<AppResponse<AppUserResponse>> CreateAsync(bool employee, string enabled)
    {
        var modules = new FixedModulePolicy(["core", "iam", enabled]);
        var unitOfWork = Substitute.For<IIamUnitOfWork>();
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            Arg.Any<Func<Task<AppResponse<AppUserResponse>>>>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>(), Arg.Any<Func<AppResponse<AppUserResponse>, bool>?>())
            .Returns(call => call.Arg<Func<Task<AppResponse<AppUserResponse>>>>()());
        var handler = new CreateAppUser(
            null!, _employees, modules, _members, unitOfWork, Substitute.For<ICurrentTenantProvider>(), Substitute.For<ICurrentActorProvider>(),
            new IamDelegation(null!, new HttpContextAccessor(), modules, null!), NullLogger<CreateAppUser>.Instance);

        return await handler.Handle(new CreateAppUserCommand(new CreateAppUserRequest(
            "ada", "ada@jamii.example", "unused", "Ada", "Achieng", null, null, "Female",
            employee ? Guid.CreateVersion7() : null, employee ? null : Guid.CreateVersion7(), null), "administrator"), CancellationToken.None);
    }
}
