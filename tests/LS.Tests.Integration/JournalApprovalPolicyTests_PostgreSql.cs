using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.Accounting.Commands;
using LS.Application.Features.Accounting.Contracts.Interfaces;
using LS.Application.Features.Accounting.Queries;
using LS.Application.Features.Accounting.Services;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.Shared.Actors.Contracts.Implementations;
using LS.Application.Features.Shared.Actors.Contracts.Interfaces;
using LS.Application.Features.Shared.Branches.Contracts.Implementations;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Features.Shared.Branches.Entities;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Common;
using LS.Persistence.Features.Accounting;
using LS.Persistence.Features.Accounting.DataContext;
using LS.Persistence.Features.Accounting.Repositories;
using LS.Persistence.Features.Shared;
using LS.Persistence.Features.Shared.DataContext;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using LS.SharedKernel.Features.Shared.Common.Enums;
using LS.Tests.Integration.TestFixtures;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>Approval policy and limits (journal controls programme, phase 4) against PostgreSQL.</summary>
public sealed class JournalApprovalPolicyTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IAsyncLifetime
{
    private const string Preparer = "01a2a200-0000-7000-8000-00000000a001";
    private const string Standard = "01a2a200-0000-7000-8000-00000000b001";
    private const string OtherStandard = "01a2a200-0000-7000-8000-00000000b002";
    private const string Senior = "01a2a200-0000-7000-8000-00000000c001";
    private const string Manager = "01a2a200-0000-7000-8000-00000000d001";

    private readonly string _database = "approval_policy_" + Guid.CreateVersion7().ToString("N");
    private readonly Tenant _tenant = new();

    private readonly ActorsWithPermissions _permissions = new ActorsWithPermissions()
        .With(Preparer, "transactions.create", "transactions.approve", "transactions.approve.senior")
        .With(Standard, "transactions.approve")
        .With(OtherStandard, "transactions.approve")
        .With(Senior, "transactions.approve.senior")
        .With(Manager, "journal-approval-policy.manage");

    private Account _debit = null!;
    private Account _credit = null!;
    private int _reference;

    public async Task InitializeAsync()
    {
        await using (var shared = Shared())
        {
            await shared.Database.EnsureCreatedAsync();
        }

        await using var accounting = Accounting();
        await accounting.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalDatabaseCreator>().CreateTablesAsync();
        _debit = Account.Create(_tenant.TenantId, "LIM-D", "Limits test debit", AccountType.Expense, null, Manager);
        _credit = Account.Create(_tenant.TenantId, "LIM-C", "Limits test credit", AccountType.Asset, null, Manager);
        accounting.AddRange(_debit, _credit);
        await accounting.SaveChangesAsync();
        await EnsurePolicyAsync();
    }

    public Task DisposeAsync()
    {
        using var connection = new Npgsql.NpgsqlConnection(ConnectionString);
        Npgsql.NpgsqlConnection.ClearPool(connection);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task A_workspace_gets_one_starting_policy_however_often_setup_runs()
    {
        await EnsurePolicyAsync();
        await Task.WhenAll(EnsurePolicyAsync(), EnsurePolicyAsync());

        await using var db = Accounting();
        Assert.Equal(1, (await db.JournalApprovalPolicyVersions.SingleAsync()).Version);
        Assert.Equal(3, await db.Set<JournalApprovalBand>().CountAsync());
    }

    [Theory]
    [InlineData(100_000, 1, 0)]
    [InlineData(100_000.01, 1, 1)]
    [InlineData(500_000, 1, 1)]
    [InlineData(500_000.01, 2, 1)]
    public async Task A_journal_keeps_the_band_it_was_submitted_in(double amount, int approvals, int senior)
    {
        var journal = await ReadAsync(await SubmitAsync((decimal)amount));

        Assert.Equal((approvals, senior), (journal.RequiredApprovals, journal.RequiredSeniorApprovals));
        Assert.NotNull(journal.ApprovalPolicyVersionId);
    }

    [Fact]
    public async Task Above_the_standard_band_a_standard_approver_is_refused_and_a_senior_one_posts()
    {
        var id = await SubmitAsync(250_000);

        await RefusedAsync(ErrorType.Forbidden, Standard, id);
        await ApprovedAsync(Senior, id, posted: true, 1, 1);

        Assert.True(Assert.Single((await ReadAsync(id)).Approvals).CountedAsSenior);
    }

    [Fact]
    public async Task A_ceiling_counts_up_to_its_amount_until_it_is_revoked()
    {
        var ceiling = await GrantAsync(Standard, 300_000);
        await ApprovedAsync(Standard, await SubmitAsync(300_000), posted: true, 1, 1);
        await RefusedAsync(ErrorType.Forbidden, Standard, await SubmitAsync(300_000.01m));
        await RefusedAsync(ErrorType.Forbidden, OtherStandard, await SubmitAsync(200_000)); // someone else's ceiling

        Assert.True((await SendAsync(Manager, new RevokeApproverCeilingCommand(ceiling))).IsSuccess);
        await RefusedAsync(ErrorType.Forbidden, Standard, await SubmitAsync(200_000));
        Assert.Equal(ErrorType.Conflict, (await SendAsync(Manager, new RevokeApproverCeilingCommand(ceiling))).Error?.Type);

        // The grant and its revocation stay, and a new one can follow.
        await GrantAsync(Standard, 400_000);
        await using var db = Accounting();
        Assert.Equal([(300_000m, Manager), (400_000m, null)], (await db.ApproverCeilings.OrderBy(c => c.MaxAmount).ToListAsync()).Select(c => (c.MaxAmount, c.RevokedBy)));
    }

    [Fact]
    public async Task The_top_band_needs_two_different_people_and_two_standard_approvers_are_not_enough()
    {
        var id = await SubmitAsync(750_000);

        await RefusedAsync(ErrorType.Forbidden, Preparer, id);
        await ApprovedAsync(Standard, id, posted: false, 1, 2);
        Assert.Equal(JournalStatus.PendingApproval, (await ReadAsync(id)).Status);

        await RefusedAsync(ErrorType.Forbidden, Standard, id); // approved already
        await RefusedAsync(ErrorType.Forbidden, OtherStandard, id);
        await RefusedAsync(ErrorType.Forbidden, Preparer, id);
        await ApprovedAsync(Senior, id, posted: true, 2, 2);

        var journal = await ReadAsync(id);
        Assert.Equal((JournalStatus.Posted, Senior), (journal.Status, journal.ReviewedBy));
        Assert.Equal([Standard, Senior], journal.Approvals.OrderBy(a => a.ApprovedAt).Select(a => a.ApproverId));
        await RefusedAsync(ErrorType.Conflict, OtherStandard, id);
    }

    [Fact]
    public async Task A_senior_approver_can_come_first()
    {
        var id = await SubmitAsync(750_000);

        await ApprovedAsync(Senior, id, posted: false, 1, 2);
        await ApprovedAsync(Standard, id, posted: true, 2, 2);
    }

    [Fact]
    public async Task A_ceiling_granted_before_the_bands_were_lowered_does_not_reach_the_new_top_band()
    {
        await GrantAsync(Standard, 500_000);
        await SavePolicyAsync(1, false, new(50_000, 1, 0), new(200_000, 1, 1), new(null, 1, 1));

        await ApprovedAsync(Standard, await SubmitAsync(200_000), posted: true, 1, 1);
        await RefusedAsync(ErrorType.Forbidden, Standard, await SubmitAsync(200_000.01m));
    }

    [Fact]
    public async Task A_change_of_policy_leaves_waiting_journals_as_they_were()
    {
        var before = await SubmitAsync(90_000);
        await SavePolicyAsync(1, true, new(10_000, 1, 0), new(null, 2, 2));
        var after = await SubmitAsync(90_000);

        Assert.Equal((2, 2), ((await ReadAsync(after)).RequiredApprovals, (await ReadAsync(after)).RequiredSeniorApprovals));
        await ApprovedAsync(Standard, before, posted: true, 1, 1); // neither the new counts nor the new branch rule
        await RefusedAsync(ErrorType.Forbidden, Standard, after);
    }

    [Fact]
    public async Task With_branch_scope_only_the_journals_branch_or_the_head_office_reviews_it()
    {
        var head = Branch.Create(_tenant.TenantId, "HQ", "Head Office", isHeadOffice: true, Manager);
        var kisumu = Branch.Create(_tenant.TenantId, "KSM", "Kisumu", isHeadOffice: false, Manager);
        var nakuru = Branch.Create(_tenant.TenantId, "NKR", "Nakuru", isHeadOffice: false, Manager);

        await using (var shared = Shared())
        {
            shared.AddRange(head, kisumu, nakuru);
            shared.AddRange(
                StaffBranchAssignment.Create(_tenant.TenantId, Standard, kisumu.Id, true, Manager),
                StaffBranchAssignment.Create(_tenant.TenantId, Standard, nakuru.Id, false, Manager),
                StaffBranchAssignment.Create(_tenant.TenantId, OtherStandard, nakuru.Id, true, Manager),
                StaffBranchAssignment.Create(_tenant.TenantId, Senior, head.Id, true, Manager));

            await shared.SaveChangesAsync();
        }

        await SavePolicyAsync(1, true, new JournalApprovalBandDto(null, 1, 0));

        var one = await SubmitAsync(500, kisumu.Id, kisumu.Id);
        await RefusedAsync(ErrorType.Forbidden, OtherStandard, one);
        Assert.Equal(ErrorType.Forbidden, (await SendAsync(OtherStandard, new RejectJournalCommand(one, "Not mine"))).Error?.Type);
        await ApprovedAsync(Standard, one, posted: true, 1, 1);
        await ApprovedAsync(Senior, await SubmitAsync(500, kisumu.Id, kisumu.Id), posted: true, 1, 1);

        // Several branches, the head office, or no branch: head office only, even for someone in each branch.
        foreach (var (debit, credit) in new (Guid?, Guid?)[] { (kisumu.Id, nakuru.Id), (head.Id, head.Id), (kisumu.Id, null), (null, null) })
        {
            var id = await SubmitAsync(500, debit, credit);
            await RefusedAsync(ErrorType.Forbidden, Standard, id);
            await ApprovedAsync(Senior, id, posted: true, 1, 1);
        }
    }

    /// <summary>Without the row lock the second approver would not see the first approval, and the journal would never be posted.</summary>
    [Fact]
    public async Task Two_people_giving_the_last_approvals_at_once_post_the_journal()
    {
        var id = await SubmitAsync(750_000);

        await using var db = Accounting(Standard);
        await using var transaction = await db.Database.BeginTransactionAsync();
        Assert.NotNull(await new JournalRepository(db).HoldForApprovalAsync(id, CancellationToken.None));
        db.Add(new JournalApproval { TenantId = _tenant.TenantId, JournalId = id, ApproverId = Standard, ApprovedAt = DateTimeOffset.UtcNow, CreatedBy = Standard });
        await db.SaveChangesAsync();

        // The first approval is made but not committed when the second begins.
        var second = SendAsync(Senior, new ApproveJournalCommand(id));
        await Task.WhenAny(second, Task.Delay(TimeSpan.FromSeconds(1)));
        await transaction.CommitAsync();

        Assert.Equal(new JournalApprovalProgressResponse(true, 2, 2), (await second).Data);
        Assert.Equal(JournalStatus.Posted, (await ReadAsync(id)).Status);
    }

    [Fact]
    public async Task A_reversal_goes_through_the_limits_too()
    {
        var original = await SubmitAsync(750_000);
        await ApprovedAsync(Standard, original, posted: false, 1, 2);
        await ApprovedAsync(Senior, original, posted: true, 2, 2);

        var reversal = await SendAsync(Preparer, new ReverseJournalCommand(original, new ReverseJournalRequest("LIM-REV", "Entered twice")));
        Assert.True(reversal.IsSuccess, reversal.Error?.Message);

        await ApprovedAsync(Standard, reversal.Data, posted: false, 1, 2);
        await RefusedAsync(ErrorType.Forbidden, OtherStandard, reversal.Data);
        await ApprovedAsync(Senior, reversal.Data, posted: true, 2, 2);

        var register = (await SendAsync(Manager, new GetJournalRegisterQuery(new()))).Data!.Items;
        Assert.All(register, row => Assert.Equal($"Name of {Standard}, Name of {Senior}", row.ApprovedBy));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_partly_approved_journal_can_still_be_rejected_or_withdrawn_and_keeps_its_approval(bool reject)
    {
        var id = await SubmitAsync(750_000);
        await ApprovedAsync(Standard, id, posted: false, 1, 2);

        var ended = reject
            ? await SendAsync(OtherStandard, new RejectJournalCommand(id, "Wrong account"))
            : await SendAsync(Preparer, new WithdrawJournalCommand(id, "Wrong account"));

        Assert.True(ended.IsSuccess, ended.Error?.Message);
        await RefusedAsync(ErrorType.Conflict, Senior, id);
        Assert.Equal(Standard, Assert.Single((await ReadAsync(id)).Approvals).ApproverId);

        var mine = Assert.Single((await SendAsync(Preparer, new GetMySubmittedJournalsQuery())).Data!);
        Assert.Equal($"Name of {Standard}", Assert.Single(mine.Approvals).ApprovedBy);
        Assert.Equal((2, 1), (mine.RequiredApprovals, mine.SeniorApprovalsNeeded));
    }

    [Fact]
    public async Task The_queue_offers_each_person_only_what_they_can_do()
    {
        var id = await SubmitAsync(750_000);
        await ApprovedAsync(Standard, id, posted: false, 1, 2);

        async Task<(bool CanApprove, bool CanReject)> OfferedAsync(string actor)
        {
            var row = Assert.Single((await SendAsync(actor, new GetPendingJournalsQuery())).Data!);
            Assert.Equal((2, 1, 1), (row.RequiredApprovals, row.SeniorApprovalsNeeded, row.Approvals.Count));
            return (row.ApproveProblem is null, row.CanReject);
        }

        Assert.Equal((false, false), await OfferedAsync(Preparer));
        Assert.Equal((false, true), await OfferedAsync(Standard));
        Assert.Equal((false, true), await OfferedAsync(OtherStandard));
        Assert.Equal((true, true), await OfferedAsync(Senior));
    }

    [Fact]
    public async Task A_policy_change_based_on_an_older_version_is_refused()
    {
        JournalApprovalBandDto[] bands = [new(null, 1, 0)];
        await SavePolicyAsync(1, false, bands);

        Assert.Equal(ErrorType.Conflict, (await SendAsync(Manager, new SaveJournalApprovalPolicyCommand(new(1, false, bands, "Late")))).Error?.Type);

        var results = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => SendAsync(Manager, new SaveJournalApprovalPolicyCommand(new(2, false, bands, "At once")))));

        Assert.Equal(3, Assert.Single(results, result => result.IsSuccess).Data);
        Assert.All(results.Where(result => !result.IsSuccess), result => Assert.Equal(ErrorType.Conflict, result.Error?.Type));
    }

    [Fact]
    public async Task Ceilings_are_granted_only_where_they_mean_something_and_never_to_oneself()
    {
        async Task<ErrorType?> TryAsync(string actor, string user, decimal amount) =>
            (await SendAsync(actor, new GrantApproverCeilingCommand(new(user, amount, "Covers leave")))).Error?.Type;

        Assert.Equal(ErrorType.Forbidden, await TryAsync(Standard, Standard.ToUpperInvariant(), 200_000));
        Assert.Equal(ErrorType.BusinessRule, await TryAsync(Manager, Senior, 200_000)); // senior already
        Assert.Equal(ErrorType.BusinessRule, await TryAsync(Standard, Manager, 200_000)); // cannot approve journals
        Assert.Equal(ErrorType.BusinessRule, await TryAsync(Manager, Standard, 500_000.01m)); // the top band

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => TryAsync(Manager, Standard, 500_000)));
        Assert.Single(results, error => error is null);
        Assert.All(results.Where(error => error is not null), error => Assert.Equal(ErrorType.Conflict, error));
    }

    [Fact]
    public async Task The_policy_page_shows_history_ceilings_approvers_and_warnings()
    {
        await GrantAsync(Standard, 150_000);
        await SavePolicyAsync(1, false, new(100_000, 1, 0), new(null, 2, 2));

        var policy = (await SendAsync(Manager, new GetJournalApprovalPolicyQuery())).Data!;

        Assert.Equal([2, 1], policy.History.Select(version => version.Version));
        Assert.Equal((2, 100_000m), (policy.Current.Version, policy.CeilingLimit));
        Assert.Equal([100_000m, null], policy.Current.Bands.Select(band => band.UpTo));
        Assert.Equal(($"Name of {Standard}", $"Name of {Manager}"), (Assert.Single(policy.Ceilings).Approver, policy.Ceilings[0].GrantedBy));
        Assert.Equal([OtherStandard], policy.Approvers.Where(approver => approver.CanReceiveCeiling).Select(approver => approver.UserId));
        Assert.Empty(policy.Warnings); // Preparer and Senior are both senior

        _permissions.With(Preparer, "transactions.create");
        Assert.Contains("2 senior approvals", Assert.Single((await SendAsync(Manager, new GetJournalApprovalPolicyQuery())).Data!.Warnings), StringComparison.Ordinal);
    }

    private async Task EnsurePolicyAsync()
    {
        await using var services = Services(ICurrentActorProvider.SystemActor);
        await services.GetRequiredService<IWorkspaceSetup>().EnsureAsync(CancellationToken.None);
    }

    private async Task<Guid> SubmitAsync(decimal amount, Guid? debitBranch = null, Guid? creditBranch = null)
    {
        await using var services = Services(Preparer);
        var submitted = await services.GetRequiredService<ILedgerService>().SubmitJournalAsync(
            $"LIM-{Interlocked.Increment(ref _reference)}",
            "Limits test",
            DateTimeOffset.UtcNow.AddDays(-1),
            [
                new CreateJournalEntryRequest { AccountId = _debit.Id, Debit = amount, BranchId = debitBranch },
                new CreateJournalEntryRequest { AccountId = _credit.Id, Credit = amount, BranchId = creditBranch }
            ],
            Preparer);

        Assert.True(submitted.IsSuccess, submitted.Error?.Message);
        return submitted.Data;
    }

    private async Task ApprovedAsync(string actor, Guid journalId, bool posted, int approvals, int required)
    {
        var result = await SendAsync(actor, new ApproveJournalCommand(journalId));
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(new JournalApprovalProgressResponse(posted, approvals, required), result.Data);
    }

    private async Task RefusedAsync(ErrorType error, string actor, Guid journalId)
    {
        var before = (await ReadAsync(journalId)).Approvals.Count;
        Assert.Equal(error, (await SendAsync(actor, new ApproveJournalCommand(journalId))).Error?.Type);
        Assert.Equal(before, (await ReadAsync(journalId)).Approvals.Count);
    }

    private async Task<Guid> GrantAsync(string userId, decimal amount)
    {
        var granted = await SendAsync(Manager, new GrantApproverCeilingCommand(new(userId, amount, "Covers leave")));
        Assert.True(granted.IsSuccess, granted.Error?.Message);
        return granted.Data;
    }

    private async Task SavePolicyAsync(int basedOn, bool branchScoped, params JournalApprovalBandDto[] bands)
    {
        var saved = await SendAsync(Manager, new SaveJournalApprovalPolicyCommand(new(basedOn, branchScoped, bands, "Board resolution")));
        Assert.True(saved.IsSuccess, saved.Error?.Message);
    }

    private async Task<Journal> ReadAsync(Guid id)
    {
        await using var db = Accounting();
        return await db.Journals.AsNoTracking().Include(j => j.Approvals).SingleAsync(j => j.Id == id);
    }

    private async Task<AppResponse<T>> SendAsync<T>(string actor, IRequest<AppResponse<T>> request)
    {
        await using var services = Services(actor);
        return await services.GetRequiredService<ISender>().Send(request);
    }

    private string ConnectionString =>
        new Npgsql.NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = _database }.ConnectionString;

    private DbContextOptions<TContext> Options<TContext>() where TContext : DbContext =>
        new DbContextOptionsBuilder<TContext>().UseNpgsql(ConnectionString).Options;

    private AccountingDBContext Accounting(string actor = Manager) => new(Options<AccountingDBContext>(), _tenant, new Actor(actor));

    private SharedDBContext Shared() => new(Options<SharedDBContext>(), _tenant, new Actor(Manager));

    private ServiceProvider Services(string actorId)
    {
        var actor = new Actor(actorId);
        var staff = Substitute.For<IStaffUserDirectory>();
        staff.GetNamesAsync(default!, default).ReturnsForAnyArgs(call =>
            call.Arg<IReadOnlyCollection<string>>().ToDictionary(id => id, id => $"Name of {id}", StringComparer.Ordinal));

        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<ICurrentTenantProvider>(_tenant);
        services.AddSingleton<ICurrentActorProvider>(actor);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IWriteConflicts, PostgresWriteConflicts>();
        services.AddSingleton(staff);
        services.AddSingleton<IActorPermissions>(_permissions);
        services.AddScoped<IActorNames, ActorNames>();
        services.AddScoped<IBranchDirectory, BranchDirectory>();
        services.AddScoped<ILedgerService, LedgerService>();
        services.AddScoped<IWorkspaceSetup, JournalApprovalPolicySetup>();
        services.AddScoped(_ => Shared());
        services.AddScoped(_ => Accounting(actorId));
        services.AddScoped<ISharedUnitOfWork, SharedUnitOfWork>();
        services.AddScoped<IAccountingUnitOfWork, AccountingUnitOfWork>();

        var implementations = typeof(SharedDBContext).Assembly.GetTypes();

        foreach (var contract in new[] { typeof(ISharedUnitOfWork), typeof(IAccountingUnitOfWork) }
            .SelectMany(unit => unit.GetProperties())
            .Select(property => property.PropertyType)
            .Where(type => type.Name.EndsWith("Repository", StringComparison.Ordinal)))
        {
            var implementation = implementations.Single(type => type.IsClass && !type.IsAbstract && contract.IsAssignableFrom(type));
            services.AddScoped(contract, sp => ActivatorUtilities.CreateInstance(sp, implementation));
        }

        services.AddMediatR(c => c.RegisterServicesFromAssemblyContaining<ApproveJournalCommand>());
        return services.BuildServiceProvider();
    }

    private sealed class Tenant : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = Guid.CreateVersion7();
    }

    private sealed class Actor(string actorId) : ICurrentActorProvider
    {
        public string ActorId => actorId;
    }
}
