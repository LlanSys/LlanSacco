using LS.Application.Features.IAM.Users.Commands;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.Tests.Integration.TestFixtures;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace LS.Tests.Integration;

/// <summary>A deleted role keeps its name: creating a role with that name brings it back, empty, and no other role takes it.</summary>
public sealed class RoleNameReuseTests_PostgreSql(WorkspaceHost host) : IClassFixture<WorkspaceHost>
{
    private static readonly string[] Administrator = ["roles.create", "roles.edit", "roles.delete"];

    [Fact]
    public async Task Creating_a_role_with_a_deleted_roles_name_brings_it_back_empty()
    {
        var workspace = await host.AddWorkspaceAsync();
        var created = await CreateAsync(workspace, "Field Officer");
        Assert.True((await SendAsync(workspace, new DeleteRoleCommand(created.Data!.Id, "administrator"))).IsSuccess);
        await AddLeftoversAsync(workspace, created.Data.Id);

        var again = await CreateAsync(workspace, " field officer ");

        Assert.True(again.IsSuccess, again.Error?.Message);
        Assert.Equal(created.Data.Id, again.Data!.Id);
        var role = await RoleAsync(workspace, created.Data.Id);
        Assert.Equal(("field officer", false, null, null), (role.Name, role.IsDeleted, role.DeletedAt, role.DeletedBy));
        await using var scope = host.Scope(workspace);
        var iam = scope.ServiceProvider.GetRequiredService<IamDBContext>();
        Assert.False(await iam.RoleClaims.AnyAsync(claim => claim.RoleId == role.Id));
        Assert.False(await iam.UserRoles.AnyAsync(holder => holder.RoleId == role.Id));
    }

    [Fact]
    public async Task A_template_role_that_comes_back_stays_linked_and_its_template_is_offered_again()
    {
        var workspace = await host.AddWorkspaceAsync("hr");
        string id;
        await using (var scope = host.Scope(workspace))
        {
            var role = new AppRole
            {
                TenantId = workspace, Name = "Payroll Officer", ModuleKey = "hr", TemplateKey = "payroll-officer", TemplateVersion = 1,
                PendingOptionalPermissionKeys = ["accounts.view"], IsDeleted = true, DeletedAt = DateTimeOffset.UtcNow, DeletedBy = "administrator"
            };
            Assert.True((await scope.ServiceProvider.GetRequiredService<RoleManager<AppRole>>().CreateAsync(role)).Succeeded);
            id = role.Id;
        }

        Assert.True((await CreateAsync(workspace, "Payroll Officer")).IsSuccess);

        var back = await RoleAsync(workspace, id);
        Assert.Equal(("payroll-officer", "hr", 0), (back.TemplateKey, back.ModuleKey, back.TemplateVersion));
        Assert.Empty(back.PendingOptionalPermissionKeys);
    }

    [Fact]
    public async Task Another_role_cannot_be_renamed_to_a_deleted_roles_name()
    {
        var workspace = await host.AddWorkspaceAsync();
        var deleted = await CreateAsync(workspace, "Field Officer");
        Assert.True((await SendAsync(workspace, new DeleteRoleCommand(deleted.Data!.Id, "administrator"))).IsSuccess);
        var other = await CreateAsync(workspace, "Desk Officer");

        var renamed = await SendAsync(workspace, new UpdateRoleCommand(other.Data!.Id, new UpdateRoleRequest("FIELD OFFICER", null), "administrator"));

        Assert.Equal(ErrorType.Conflict, renamed.Error?.Type);
        Assert.Equal("Desk Officer", (await RoleAsync(workspace, other.Data.Id)).Name);
        Assert.True((await RoleAsync(workspace, deleted.Data.Id)).IsDeleted);

        // Changing only the case of its own name is not a rename.
        Assert.True((await SendAsync(workspace, new UpdateRoleCommand(other.Data.Id, new UpdateRoleRequest("desk officer", null), "administrator"))).IsSuccess);
    }

    [Fact]
    public async Task A_deleted_role_of_another_workspace_does_not_count()
    {
        var first = await host.AddWorkspaceAsync();
        var second = await host.AddWorkspaceAsync();
        var deleted = await CreateAsync(first, "Field Officer");
        Assert.True((await SendAsync(first, new DeleteRoleCommand(deleted.Data!.Id, "administrator"))).IsSuccess);

        var created = await CreateAsync(second, "Field Officer");

        Assert.True(created.IsSuccess, created.Error?.Message);
        Assert.NotEqual(deleted.Data.Id, created.Data!.Id);
        Assert.True((await RoleAsync(first, deleted.Data.Id)).IsDeleted);
    }

    [Fact]
    public async Task A_role_that_exists_is_still_refused()
    {
        var workspace = await host.AddWorkspaceAsync();
        Assert.True((await CreateAsync(workspace, "Field Officer")).IsSuccess);

        Assert.Equal(ErrorType.Conflict, (await CreateAsync(workspace, "FIELD OFFICER")).Error?.Type);
    }

    private Task<AppResponse<AdminRoleListResponse>> CreateAsync(Guid workspace, string name)
        => SendAsync(workspace, new CreateRoleCommand(new CreateRoleRequest(name, null), "administrator"));

    private Task<AppResponse<AdminRoleListResponse>> SendAsync(Guid workspace, UpdateRoleCommand command)
        => HandleAsync<UpdateRole, UpdateRoleCommand, AppResponse<AdminRoleListResponse>>(workspace, command);

    private Task<AppResponse<bool>> SendAsync(Guid workspace, DeleteRoleCommand command)
        => HandleAsync<DeleteRole, DeleteRoleCommand, AppResponse<bool>>(workspace, command);

    private Task<AppResponse<AdminRoleListResponse>> SendAsync(Guid workspace, CreateRoleCommand command)
        => HandleAsync<CreateRole, CreateRoleCommand, AppResponse<AdminRoleListResponse>>(workspace, command);

    private async Task<TResponse> HandleAsync<THandler, TRequest, TResponse>(Guid workspace, TRequest request)
        where THandler : IRequestHandler<TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        await using var scope = host.Scope(workspace);
        WorkspaceHost.SignIn(scope, Administrator);
        var handler = ActivatorUtilities.CreateInstance<THandler>(scope.ServiceProvider, NullLoggerFactory.Instance.CreateLogger<THandler>());
        return await handler.Handle(request, CancellationToken.None);
    }

    private async Task AddLeftoversAsync(Guid workspace, string roleId)
    {
        await using var scope = host.Scope(workspace);
        var iam = scope.ServiceProvider.GetRequiredService<IamDBContext>();
        var user = new AppUser { TenantId = workspace, UserName = $"{Guid.CreateVersion7():N}@jamii.example", FirstName = "Ada", LastName = "Achieng" };
        Assert.True((await scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>().CreateAsync(user)).Succeeded);
        iam.RoleClaims.Add(new IdentityRoleClaim<string> { RoleId = roleId, ClaimType = "permission", ClaimValue = "roles.view" });
        iam.UserRoles.Add(new IdentityUserRole<string> { RoleId = roleId, UserId = user.Id });
        await iam.SaveChangesAsync();
    }

    private async Task<AppRole> RoleAsync(Guid workspace, string id)
    {
        await using var scope = host.Scope(workspace);
        return await scope.ServiceProvider.GetRequiredService<IamDBContext>().Roles.IgnoreQueryFilters().AsNoTracking().SingleAsync(role => role.Id == id);
    }
}
