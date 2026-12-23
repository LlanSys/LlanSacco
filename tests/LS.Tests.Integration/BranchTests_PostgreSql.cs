using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.Services;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.Shared.Branches;
using LS.Application.Features.Shared.Branches.Commands;
using LS.Application.Features.Shared.Branches.Contracts.Implementations;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.Application.Features.Shared.Branches.Queries;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Features.Shared.Branches.Entities;
using LS.Domain.Features.Shared.Branches.Enums;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Common;
using LS.Persistence.Features.Accounting;
using LS.Persistence.Features.Accounting.DataContext;
using LS.Persistence.Features.Shared;
using LS.Persistence.Features.Shared.DataContext;
using LS.SharedKernel.Features.Accounting.Dtos;
using LS.SharedKernel.Features.Shared.Branches.Dtos;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.Tests.Integration.TestFixtures;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LS.Tests.Integration;

/// <summary>Branches (journal controls programme, phase 1) against PostgreSQL.</summary>
public sealed class BranchTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IAsyncLifetime
{
    private const string Administrator = "01a26f65-0000-7000-8000-00000000a001";
    private const string Teller = "01a26f65-0000-7000-8000-00000000b001";
    private const string Cashier = "01a26f65-0000-7000-8000-00000000b002";

    private readonly string _databaseName = "branches_" + Guid.CreateVersion7().ToString("N");

    public async Task InitializeAsync()
    {
        var tenant = new Tenant();

        await using (var shared = new SharedDBContext(Options<SharedDBContext>(), tenant, new Actor(Administrator)))
        {
            await shared.Database.EnsureCreatedAsync();
        }

        // Accounting lives in the same database, as in production, so its tables are added beside Shared's.
        await using var accounting = new AccountingDBContext(Options<AccountingDBContext>(), tenant, new Actor(Administrator));
        var creator = accounting.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalDatabaseCreator>();
        await creator.CreateTablesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Each_workspace_sees_only_its_own_branches_and_may_reuse_codes()
    {
        var first = new Tenant();
        var second = new Tenant();

        await RunSetupAsync(first);
        await RunSetupAsync(second);

        await using (var services = Services(first, Administrator))
        {
            var created = await services.GetRequiredService<ISender>()
                .Send(new CreateBranchCommand(new SaveBranchRequest { Code = "nrb-01", Name = "Nairobi CBD" }));

            Assert.True(created.IsSuccess, created.Error?.Message);
            Assert.Equal("NRB-01", created.Data!.Code);
        }

        await using (var services = Services(second, Administrator))
        {
            var branches = await services.GetRequiredService<ISender>().Send(new GetBranchesQuery(IncludeInactive: true));
            var only = Assert.Single(branches.Data!);
            Assert.Equal(Branch.HeadOfficeCode, only.Code);

            var directory = services.GetRequiredService<IBranchDirectory>();
            var firstHeadOffice = await HeadOfficeIdAsync(first);
            Assert.False(await directory.IsActiveAsync(firstHeadOffice, CancellationToken.None));
            Assert.Equal([firstHeadOffice], await directory.FindUnusableAsync([firstHeadOffice], CancellationToken.None));

            var sameCode = await services.GetRequiredService<ISender>()
                .Send(new CreateBranchCommand(new SaveBranchRequest { Code = "NRB-01", Name = "Nairobi" }));

            Assert.True(sameCode.IsSuccess, sameCode.Error?.Message);
        }
    }

    [Fact]
    public async Task A_new_workspace_gets_one_head_office_and_repeated_setup_changes_nothing()
    {
        var tenant = new Tenant();

        await RunSetupAsync(tenant);
        await RunSetupAsync(tenant);

        await using var db = new SharedDBContext(Options<SharedDBContext>(), tenant, new Actor(Administrator));
        var branch = Assert.Single(await db.Branches.ToListAsync());
        Assert.True(branch.IsHeadOffice);
        Assert.True(branch.IsActive);
        Assert.Equal(Branch.HeadOfficeCode, branch.Code);
        Assert.Equal(Branch.HeadOfficeName, branch.Name);

        // A SACCO that renamed its head office keeps its own name.
        branch.Rename("MAIN", "Main Office", Administrator);
        await db.SaveChangesAsync();
        await RunSetupAsync(tenant);
        Assert.Equal("MAIN", (await db.Branches.AsNoTracking().SingleAsync()).Code);
    }

    [Fact]
    public async Task A_workspace_cannot_hold_two_head_offices()
    {
        var tenant = new Tenant();
        await RunSetupAsync(tenant);

        await using var db = new SharedDBContext(Options<SharedDBContext>(), tenant, new Actor(Administrator));
        db.Branches.Add(Branch.Create(tenant.TenantId, "HQ2", "Second head office", isHeadOffice: true, Administrator));

        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.True(new PostgresWriteConflicts().IsConflict(refused));
    }

    [Fact]
    public async Task Moving_the_head_office_leaves_exactly_one_and_the_head_office_cannot_be_deactivated()
    {
        var tenant = new Tenant();
        await RunSetupAsync(tenant);
        var oldHeadOffice = await HeadOfficeIdAsync(tenant);

        await using var services = Services(tenant, Administrator);
        var sender = services.GetRequiredService<ISender>();
        var mombasa = (await sender.Send(new CreateBranchCommand(new SaveBranchRequest { Code = "MSA", Name = "Mombasa" }))).Data!;

        var refused = await sender.Send(new SetBranchActiveCommand(oldHeadOffice, IsActive: false));
        Assert.Equal(ErrorType.BusinessRule, refused.Error?.Type);

        var moved = await sender.Send(new MakeHeadOfficeCommand(mombasa.Id));
        Assert.True(moved.IsSuccess, moved.Error?.Message);

        await using var db = new SharedDBContext(Options<SharedDBContext>(), tenant, new Actor(Administrator));
        var headOffice = Assert.Single(await db.Branches.Where(b => b.IsHeadOffice).ToListAsync());
        Assert.Equal(mombasa.Id, headOffice.Id);

        var deactivated = await sender.Send(new SetBranchActiveCommand(oldHeadOffice, IsActive: false));
        Assert.True(deactivated.IsSuccess, deactivated.Error?.Message);

        var inactiveHeadOffice = await sender.Send(new MakeHeadOfficeCommand(oldHeadOffice));
        Assert.Equal(ErrorType.BusinessRule, inactiveHeadOffice.Error?.Type);
    }

    [Fact]
    public async Task Concurrent_head_office_changes_leave_one_head_office()
    {
        var tenant = new Tenant();
        await RunSetupAsync(tenant);
        Guid[] candidates;

        await using (var services = Services(tenant, Administrator))
        {
            var sender = services.GetRequiredService<ISender>();
            candidates =
            [
                (await sender.Send(new CreateBranchCommand(new SaveBranchRequest { Code = "KSM", Name = "Kisumu" }))).Data!.Id,
                (await sender.Send(new CreateBranchCommand(new SaveBranchRequest { Code = "NKR", Name = "Nakuru" }))).Data!.Id
            ];
        }

        var results = await Task.WhenAll(candidates.Select(async id =>
        {
            await using var services = Services(tenant, Administrator);
            return await services.GetRequiredService<ISender>().Send(new MakeHeadOfficeCommand(id));
        }));

        Assert.Contains(results, result => result.IsSuccess);
        Assert.All(results.Where(r => !r.IsSuccess), r => Assert.Equal(ErrorType.Conflict, r.Error?.Type));

        await using var db = new SharedDBContext(Options<SharedDBContext>(), tenant, new Actor(Administrator));
        Assert.Single(await db.Branches.Where(b => b.IsHeadOffice).ToListAsync());
    }

    [Fact]
    public async Task Every_assignment_change_is_recorded_and_removal_is_a_soft_delete()
    {
        var tenant = new Tenant();
        await RunSetupAsync(tenant);
        var headOffice = await HeadOfficeIdAsync(tenant);

        await using var services = Services(tenant, Administrator);
        var sender = services.GetRequiredService<ISender>();
        var eldoret = (await sender.Send(new CreateBranchCommand(new SaveBranchRequest { Code = "ELD", Name = "Eldoret" }))).Data!;

        Assert.True((await sender.Send(new AssignStaffBranchCommand(Teller, new AssignStaffBranchRequest { BranchId = headOffice }))).IsSuccess);
        Assert.True((await sender.Send(new AssignStaffBranchCommand(Teller, new AssignStaffBranchRequest { BranchId = eldoret.Id, IsPrimary = true }))).IsSuccess);
        var duplicate = await sender.Send(new AssignStaffBranchCommand(Teller, new AssignStaffBranchRequest { BranchId = eldoret.Id }));
        Assert.Equal(ErrorType.Conflict, duplicate.Error?.Type);
        Assert.True((await sender.Send(new UnassignStaffBranchCommand(Teller, headOffice))).IsSuccess);

        var staff = (await sender.Send(new GetStaffBranchesQuery(Teller))).Data!;
        var current = Assert.Single(staff.Assignments);
        Assert.Equal(eldoret.Id, current.BranchId);
        Assert.True(current.IsPrimary);
        Assert.All(staff.History, change => Assert.Equal(StaffUsers.NameOf(Administrator), change.ChangedBy));

        await using var db = new SharedDBContext(Options<SharedDBContext>(), tenant, new Actor(Administrator));
        var changes = await db.StaffBranchAssignmentChanges.Where(c => c.UserId == Teller).ToListAsync();

        // Changes saved in one commit can share a timestamp, so each branch's record is compared as a set.
        StaffBranchAssignmentChangeKind[] KindsFor(Guid branchId) =>
            [.. changes.Where(c => c.BranchId == branchId).Select(c => c.Kind).Order()];

        Assert.Equal(
            [
                StaffBranchAssignmentChangeKind.Assigned,
                StaffBranchAssignmentChangeKind.Unassigned,
                StaffBranchAssignmentChangeKind.MadePrimary,
                StaffBranchAssignmentChangeKind.NoLongerPrimary
            ],
            KindsFor(headOffice));

        Assert.Equal([StaffBranchAssignmentChangeKind.Assigned, StaffBranchAssignmentChangeKind.MadePrimary], KindsFor(eldoret.Id));
        Assert.All(changes, c => Assert.Equal(Administrator, c.ChangedBy));

        var removed = await db.StaffBranchAssignments.IgnoreQueryFilters()
            .SingleAsync(a => a.TenantId == tenant.TenantId && a.UserId == Teller && a.BranchId == headOffice);

        Assert.True(removed.IsDeleted);
        Assert.Equal(Administrator, removed.DeletedBy);

        // A removed assignment does not block assigning the same branch again.
        Assert.True((await sender.Send(new AssignStaffBranchCommand(Teller, new AssignStaffBranchRequest { BranchId = headOffice }))).IsSuccess);
    }

    [Fact]
    public async Task Staff_cannot_change_their_own_branches_and_inactive_branches_cannot_be_assigned()
    {
        var tenant = new Tenant();
        await RunSetupAsync(tenant);
        var headOffice = await HeadOfficeIdAsync(tenant);

        await using var services = Services(tenant, Administrator);
        var sender = services.GetRequiredService<ISender>();

        var self = await sender.Send(new AssignStaffBranchCommand(Administrator, new AssignStaffBranchRequest { BranchId = headOffice }));
        Assert.Equal(ErrorType.Forbidden, self.Error?.Type);

        var unknownUser = await sender.Send(new AssignStaffBranchCommand("not-a-staff-user", new AssignStaffBranchRequest { BranchId = headOffice }));
        Assert.Equal(ErrorType.NotFound, unknownUser.Error?.Type);

        var closed = (await sender.Send(new CreateBranchCommand(new SaveBranchRequest { Code = "THK", Name = "Thika" }))).Data!;
        await sender.Send(new SetBranchActiveCommand(closed.Id, IsActive: false));
        var inactive = await sender.Send(new AssignStaffBranchCommand(Cashier, new AssignStaffBranchRequest { BranchId = closed.Id }));
        Assert.Equal(ErrorType.BusinessRule, inactive.Error?.Type);

        await using var db = new SharedDBContext(Options<SharedDBContext>(), tenant, new Actor(Administrator));
        Assert.False(await db.StaffBranchAssignmentChanges.AnyAsync());
    }

    [Fact]
    public async Task Journal_lines_must_use_an_active_branch_of_the_workspace()
    {
        var tenant = new Tenant();
        var otherTenant = new Tenant();
        await RunSetupAsync(tenant);
        await RunSetupAsync(otherTenant);
        var headOffice = await HeadOfficeIdAsync(tenant);
        var otherHeadOffice = await HeadOfficeIdAsync(otherTenant);

        Guid closedId;

        await using (var services = Services(tenant, Administrator))
        {
            var sender = services.GetRequiredService<ISender>();
            closedId = (await sender.Send(new CreateBranchCommand(new SaveBranchRequest { Code = "NYR", Name = "Nyeri" }))).Data!.Id;
            await sender.Send(new SetBranchActiveCommand(closedId, IsActive: false));
        }

        var debit = Account.Create(tenant.TenantId, "BR-D", "Branch test debit", AccountType.Expense, null, Administrator);
        var credit = Account.Create(tenant.TenantId, "BR-C", "Branch test credit", AccountType.Asset, null, Administrator);

        await using (var setup = new AccountingDBContext(Options<AccountingDBContext>(), tenant, new Actor(Administrator)))
        {
            setup.AddRange(debit, credit);
            await setup.SaveChangesAsync();
        }

        async Task<ErrorType?> SubmitAsync(string reference, Guid? branchId)
        {
            await using var services = Services(tenant, Teller);
            var ledger = services.GetRequiredService<ILedgerService>();
            var result = await ledger.SubmitJournalAsync(
                reference,
                "Branch test",
                DateTimeOffset.UtcNow,
                [
                    new CreateJournalEntryRequest { AccountId = debit.Id, Debit = 250, BranchId = branchId },
                    new CreateJournalEntryRequest { AccountId = credit.Id, Credit = 250 }
                ],
                Teller);

            return result.IsSuccess ? null : result.Error?.Type;
        }

        Assert.Null(await SubmitAsync("BR-ACTIVE", headOffice));
        Assert.Null(await SubmitAsync("BR-NONE", null));
        Assert.Equal(ErrorType.BusinessRule, await SubmitAsync("BR-CLOSED", closedId));
        Assert.Equal(ErrorType.BusinessRule, await SubmitAsync("BR-OTHER-WORKSPACE", otherHeadOffice));
        Assert.Equal(ErrorType.BusinessRule, await SubmitAsync("BR-UNKNOWN", Guid.CreateVersion7()));

        await using var db = new AccountingDBContext(Options<AccountingDBContext>(), tenant, new Actor(Administrator));
        Assert.Equal(["BR-ACTIVE", "BR-NONE"], await db.Journals.OrderBy(j => j.ReferenceNumber).Select(j => j.ReferenceNumber).ToListAsync());
    }

    [Fact]
    public async Task A_journal_of_a_closed_branch_can_still_be_reversed_and_found()
    {
        var tenant = new Tenant();
        await RunSetupAsync(tenant);
        var debit = Account.Create(tenant.TenantId, "RV-D", "Reversal test debit", AccountType.Expense, null, Administrator);
        var credit = Account.Create(tenant.TenantId, "RV-C", "Reversal test credit", AccountType.Asset, null, Administrator);

        await using (var setup = new AccountingDBContext(Options<AccountingDBContext>(), tenant, new Actor(Administrator)))
        {
            setup.AddRange(debit, credit);
            await setup.SaveChangesAsync();
        }

        await using var teller = Services(tenant, Teller);
        await using var administrator = Services(tenant, Administrator);
        var enters = teller.GetRequiredService<ISender>();
        var approves = administrator.GetRequiredService<ISender>();
        var branchId = (await approves.Send(new CreateBranchCommand(new SaveBranchRequest { Code = "KSM", Name = "Kisumu" }))).Data!.Id;
        var original = await teller.GetRequiredService<ILedgerService>().SubmitJournalAsync(
            "RV-1",
            "Before the branch closed",
            DateTimeOffset.UtcNow.AddDays(-1),
            [
                new CreateJournalEntryRequest { AccountId = debit.Id, Debit = 75, BranchId = branchId },
                new CreateJournalEntryRequest { AccountId = credit.Id, Credit = 75 }
            ],
            Teller);

        Assert.True((await approves.Send(new LS.Application.Features.Accounting.Commands.ApproveJournalCommand(original.Data))).IsSuccess);
        await approves.Send(new SetBranchActiveCommand(branchId, IsActive: false));

        var reversal = await enters.Send(new LS.Application.Features.Accounting.Commands.ReverseJournalCommand(
            original.Data, new ReverseJournalRequest("RV-1-REV", "Wrong branch")));

        Assert.True(reversal.IsSuccess, reversal.Error?.Message);
        var approval = await approves.Send(new LS.Application.Features.Accounting.Commands.ApproveJournalCommand(reversal.Data));
        Assert.True(approval.IsSuccess, approval.Error?.Message);

        var register = await approves.Send(new LS.Application.Features.Accounting.Queries.GetJournalRegisterQuery(new() { BranchId = branchId }));
        Assert.Equal(["RV-1-REV", "RV-1"], register.Data!.Items.Select(journal => journal.ReferenceNumber));
        Assert.All(register.Data.Items, journal => Assert.Contains(journal.Lines, line => line.BranchName == "KSM - Kisumu"));

        var filter = await approves.Send(new LS.Application.Features.Accounting.Queries.GetRegisterBranchesQuery());
        Assert.False(Assert.Single(filter.Data!, branch => branch.Id == branchId).IsActive);
    }

    [Fact]
    public async Task A_pending_journal_whose_branch_was_deactivated_is_not_approved()
    {
        var tenant = new Tenant();
        await RunSetupAsync(tenant);

        Guid branchId;

        await using (var services = Services(tenant, Administrator))
        {
            branchId = (await services.GetRequiredService<ISender>()
                .Send(new CreateBranchCommand(new SaveBranchRequest { Code = "MCH", Name = "Machakos" }))).Data!.Id;
        }

        var debit = Account.Create(tenant.TenantId, "AP-D", "Approval test debit", AccountType.Expense, null, Administrator);
        var credit = Account.Create(tenant.TenantId, "AP-C", "Approval test credit", AccountType.Asset, null, Administrator);

        await using (var setup = new AccountingDBContext(Options<AccountingDBContext>(), tenant, new Actor(Administrator)))
        {
            setup.AddRange(debit, credit);
            await setup.SaveChangesAsync();
        }

        Guid journalId;

        await using (var services = Services(tenant, Teller))
        {
            journalId = (await services.GetRequiredService<ILedgerService>().SubmitJournalAsync(
                "AP-1",
                "Approval after branch closed",
                DateTimeOffset.UtcNow,
                [
                    new CreateJournalEntryRequest { AccountId = debit.Id, Debit = 75, BranchId = branchId },
                    new CreateJournalEntryRequest { AccountId = credit.Id, Credit = 75 }
                ],
                Teller)).Data;
        }

        await using (var services = Services(tenant, Administrator))
        {
            await services.GetRequiredService<ISender>().Send(new SetBranchActiveCommand(branchId, IsActive: false));
            var approval = await services.GetRequiredService<ISender>()
                .Send(new LS.Application.Features.Accounting.Commands.ApproveJournalCommand(journalId));

            Assert.Equal(ErrorType.BusinessRule, approval.Error?.Type);
        }

        await using var db = new AccountingDBContext(Options<AccountingDBContext>(), tenant, new Actor(Administrator));
        Assert.Equal(JournalStatus.PendingApproval, (await db.Journals.SingleAsync(j => j.Id == journalId)).Status);
    }

    private async Task RunSetupAsync(Tenant tenant)
    {
        await using var services = Services(tenant, ICurrentActorProvider.SystemActor);
        await services.GetRequiredService<BranchesSetup>().EnsureAsync(CancellationToken.None);
    }

    private async Task<Guid> HeadOfficeIdAsync(Tenant tenant)
    {
        await using var db = new SharedDBContext(Options<SharedDBContext>(), tenant, new Actor(Administrator));
        return await db.Branches.Where(b => b.IsHeadOffice).Select(b => b.Id).SingleAsync();
    }

    private DbContextOptions<TContext> Options<TContext>() where TContext : DbContext =>
        new DbContextOptionsBuilder<TContext>()
            .UseNpgsql(new Npgsql.NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = _databaseName }.ConnectionString)
            .Options;

    private ServiceProvider Services(Tenant tenant, string actorId)
    {
        var actor = new Actor(actorId);
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<ICurrentTenantProvider>(tenant);
        services.AddSingleton<ICurrentActorProvider>(actor);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IWriteConflicts, PostgresWriteConflicts>();
        services.AddSingleton<IStaffUserDirectory>(new StaffUsers(Administrator, Teller, Cashier));
        services.AddScoped(_ => new SharedDBContext(Options<SharedDBContext>(), tenant, actor));
        services.AddScoped(_ => new AccountingDBContext(Options<AccountingDBContext>(), tenant, actor));
        RegisterRepositories<ISharedUnitOfWork>(services);
        RegisterRepositories<IAccountingUnitOfWork>(services);
        services.AddScoped<ISharedUnitOfWork, SharedUnitOfWork>();
        services.AddScoped<IAccountingUnitOfWork, AccountingUnitOfWork>();
        services.AddScoped<IBranchDirectory, BranchDirectory>();
        services.AddScoped<LS.Application.Features.Shared.Actors.Contracts.Interfaces.IActorNames, LS.Application.Features.Shared.Actors.Contracts.Implementations.ActorNames>();
        ActorsWithPermissions.Register(services);
        services.AddScoped<ILedgerService, LedgerService>();
        services.AddScoped<BranchesSetup>();
        services.AddMediatR(c => c.RegisterServicesFromAssemblyContaining<CreateBranchCommand>());
        return services.BuildServiceProvider();
    }

    private static void RegisterRepositories<TUnitOfWork>(IServiceCollection services)
    {
        var implementations = typeof(SharedDBContext).Assembly.GetTypes();

        foreach (var property in typeof(TUnitOfWork).GetProperties().Where(p => p.PropertyType.Name.EndsWith("Repository", StringComparison.Ordinal)))
        {
            var contract = property.PropertyType;
            var implementation = implementations.Single(t => t.IsClass && !t.IsAbstract && contract.IsAssignableFrom(t));
            services.AddScoped(contract, sp => ActivatorUtilities.CreateInstance(sp, implementation));
        }
    }

    private sealed class Tenant : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = Guid.CreateVersion7();
    }

    private sealed class Actor(string actorId) : ICurrentActorProvider
    {
        public string ActorId => actorId;
    }

    private sealed class StaffUsers(params string[] userIds) : IStaffUserDirectory
    {
        public Task<bool> IsStaffUserAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(userIds.Contains(userId, StringComparer.OrdinalIgnoreCase));

        public Task<IReadOnlyDictionary<string, string>> GetNamesAsync(
            IReadOnlyCollection<string> ids,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, string>>(ids.ToDictionary(id => id, NameOf, StringComparer.Ordinal));

        public static string NameOf(string userId) => $"Name of {userId}";
    }
}
