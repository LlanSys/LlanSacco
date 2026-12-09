using LS.Application.Features.Banking.Contracts.Implementations;
using LS.Application.Features.Banking.Contracts.Interfaces;
using LS.Application.Features.Loans.Contracts.Implementations;
using LS.Application.Features.Loans.Contracts.Interfaces;
using LS.Application.Features.Membership.Contracts.Implementations;
using LS.Application.Features.Membership.Contracts.Interfaces;
using LS.Domain.Features.Banking.Contracts;
using LS.Domain.Features.Banking.Savings.Entities;
using LS.Domain.Features.Banking.Savings.Enums;
using LS.Domain.Features.Banking.Shares.Entities;
using LS.Domain.Features.Loans.Contracts;
using LS.Domain.Features.Loans.Entities;
using LS.Domain.Features.Loans.Enums;
using LS.Domain.Features.Membership.Contracts;
using LS.Domain.Features.Membership.Entities;
using LS.Domain.Features.Membership.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.Banking.DataContext;
using LS.Persistence.Features.Loans;
using LS.Persistence.Features.Loans.DataContext;
using LS.Persistence.Features.Membership;
using LS.Persistence.Features.Membership.DataContext;
using LS.Tests.Integration.TestFixtures;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LS.Tests.Integration;

/// <summary>
/// Proves the query contracts other contexts use to read Banking, Loans and Membership data return what the
/// handlers used to read directly from those contexts' repositories.
/// </summary>
public abstract class CrossContextContractTests<TFixture>(TFixture fixture) : IClassFixture<TFixture> where TFixture : DbFixture
{
    private const string ActorId = "00000000-0000-0000-0000-000000000001";
    private readonly string _database = "contracts_" + Guid.CreateVersion7().ToString("N");
    private readonly Tenant _tenant = new(Guid.CreateVersion7());
    private readonly Actor _actor = new();

    private sealed record Tenant(Guid TenantId) : ICurrentTenantProvider;

    private sealed class Actor : ICurrentActorProvider
    {
        public string ActorId => CrossContextContractTests<TFixture>.ActorId;
    }

    private DbContextOptions<TContext> Options<TContext>(string suffix) where TContext : DbContext =>
        new DbContextOptionsBuilder<TContext>()
            .UseNpgsql(new Npgsql.NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = _database + suffix }.ConnectionString)
            .Options;

    private BankingDBContext Banking(Tenant? tenant = null) => new(Options<BankingDBContext>("_banking"), tenant ?? _tenant, _actor);

    private LoansDBContext Loans(Tenant? tenant = null) => new(Options<LoansDBContext>("_loans"), tenant ?? _tenant, _actor);

    private MembershipDBContext Membership(Tenant? tenant = null) => new(Options<MembershipDBContext>("_membership"), tenant ?? _tenant, _actor);

    private ServiceProvider Services()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<ICurrentTenantProvider>(_tenant);
        services.AddSingleton<ICurrentActorProvider>(_actor);
        services.AddSingleton(Substitute.For<IPublisher>());
        services.AddScoped(_ => Banking());
        services.AddScoped(_ => Loans());
        services.AddScoped(_ => Membership());
        var implementations = typeof(BankingDBContext).Assembly.GetTypes();

        foreach (var contract in new[] { typeof(IBankingUnitOfWork), typeof(ILoansUnitOfWork), typeof(IMembershipUnitOfWork) }
            .SelectMany(unit => unit.GetProperties())
            .Select(property => property.PropertyType)
            .Distinct())
        {
            var implementation = implementations.Single(t => t.IsClass && !t.IsAbstract && contract.IsAssignableFrom(t));
            services.AddScoped(contract, sp => ActivatorUtilities.CreateInstance(sp, implementation));
        }

        var banking = implementations.Single(t => t.IsClass && !t.IsAbstract && typeof(IBankingUnitOfWork).IsAssignableFrom(t));
        services.AddScoped(typeof(IBankingUnitOfWork), sp => ActivatorUtilities.CreateInstance(sp, banking));
        services.AddScoped<ILoansUnitOfWork, LoansUnitOfWork>();
        services.AddScoped<IMembershipUnitOfWork, MembershipUnitOfWork>();
        services.AddScoped<IMemberFundsQueries, MemberFundsQueries>();
        services.AddScoped<ICheckoffDepositTargets, CheckoffDepositTargets>();
        services.AddScoped<ILoanOwnershipQueries, LoanOwnershipQueries>();
        services.AddScoped<IMemberDirectory, MemberDirectory>();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Member_funds_keep_credit_and_guarantee_balance_rules()
    {
        var member = Guid.CreateVersion7();
        Guid guaranteeAccount, strainedAccount, belowMinimumAccount;

        await using (var db = Banking())
        {
            await db.Database.EnsureCreatedAsync();
            var guarantee = SavingsProduct.Create("Guarantee", "GUA", 0, 5000, true, 0, null, null, false, ActorId);
            guarantee.AllowsGuarantorReservations = true;
            guarantee.CountsTowardLoanLimit = true;
            var reserve = SavingsProduct.Create("Reserve", "RES", 0, 5000, true, 0, null, null, false, ActorId);
            reserve.AllowsGuarantorReservations = true;
            reserve.CountsTowardLoanLimit = true;
            var dormantProduct = SavingsProduct.Create("Dormant", "DOR", 0, 0, true, 0, null, null, false, ActorId);
            dormantProduct.AllowsGuarantorReservations = true;
            dormantProduct.CountsTowardLoanLimit = true;
            var holiday = SavingsProduct.Create("Holiday", "HOL", 0, 1000, true, 0, null, null, false, ActorId);
            var retired = SavingsProduct.Create("Retired", "RET", 0, 0, true, 0, null, null, false, ActorId);
            retired.AllowsGuarantorReservations = true;
            retired.CountsTowardLoanLimit = true;
            retired.IsActive = false;

            var main = Account(member, guarantee, balance: 50000, locked: 10000);
            var strained = Account(member, reserve, balance: 6000, locked: 2000);
            var belowMinimum = Account(member, holiday, balance: 500);
            var dormant = Account(member, dormantProduct, balance: 7000);
            dormant.IsActive = false;
            var onRetiredProduct = Account(member, retired, balance: 3000);
            var stranger = Account(Guid.CreateVersion7(), guarantee, balance: 999999);

            var shares = ShareProduct.Create("Shares", "SHR", 10, 1, ActorId);
            var shareAccount = ShareAccount.Create(member, shares.Id, ActorId);
            shareAccount.AddShares(30, 10, ActorId);
            var strangerShares = ShareAccount.Create(Guid.CreateVersion7(), shares.Id, ActorId);
            strangerShares.AddShares(1000, 10, ActorId);

            db.AddRange(guarantee, reserve, dormantProduct, holiday, retired, main, strained, belowMinimum, dormant, onRetiredProduct, stranger, shares, shareAccount, strangerShares);
            await db.SaveChangesAsync();
            (guaranteeAccount, strainedAccount, belowMinimumAccount) = (main.Id, strained.Id, belowMinimum.Id);
        }

        await using var services = Services();
        await using var scope = services.CreateAsyncScope();
        var funds = scope.ServiceProvider.GetRequiredService<IMemberFundsQueries>();

        // Credit scoring sums every savings balance and share value the member holds.
        var holdings = await funds.GetHoldingsAsync(member, CancellationToken.None);
        Assert.Equal(50000m + 6000 + 500 + 7000 + 3000, holdings.TotalSavings);
        Assert.Equal(300m, holdings.TotalShares);

        // The loan limit counts only active accounts on active products that count toward it.
        Assert.Equal(56000m, await funds.GetLoanLimitDepositsAsync(member, CancellationToken.None));
        Assert.Equal(0m, await funds.GetLoanLimitDepositsAsync(Guid.CreateVersion7(), CancellationToken.None));

        // A guarantor sees only pledgeable accounts, with availability floored at zero.
        var pledgeable = await funds.ListPledgeableAccountsAsync(member, CancellationToken.None);
        // Ids made in the same millisecond have random low bits, so compare membership, then PostgreSQL's uuid order.
        Assert.Equal(new[] { guaranteeAccount, strainedAccount }.Order(), pledgeable.Select(x => x.Id).Order());
        Assert.Equal(InUuidOrder(pledgeable.Select(x => x.Id)), pledgeable.Select(x => x.Id));
        Assert.Equal(35000m, pledgeable.Single(x => x.Id == guaranteeAccount).AvailableBalance);
        Assert.Equal(0m, pledgeable.Single(x => x.Id == strainedAccount).AvailableBalance);
        Assert.Equal("Guarantee", pledgeable.Single(x => x.Id == guaranteeAccount).ProductName);
        Assert.Equal("Reserve", pledgeable.Single(x => x.Id == strainedAccount).ProductName);

        // Credit review sees every account, unfloored, with locked funds and status.
        var review = await funds.ListGuarantorReviewAccountsAsync(member, CancellationToken.None);
        Assert.Equal(5, review.Count);
        Assert.Equal(InUuidOrder(review.Select(x => x.Id)), review.Select(x => x.Id));
        var strainedReview = review.Single(x => x.Id == strainedAccount);
        Assert.Equal(-1000m, strainedReview.AvailableBalance);
        Assert.Equal(2000m, strainedReview.LockedFunds);
        Assert.Equal("Holiday (HOL)", review.Single(x => x.Id == belowMinimumAccount).ProductName);
        Assert.Equal(-500m, review.Single(x => x.Id == belowMinimumAccount).AvailableBalance);
        Assert.Single(review, x => !x.IsActive);
    }

    [Fact]
    public async Task Checkoff_targets_require_one_default_product_and_keep_the_product_of_a_replayed_deduction()
    {
        var member = Guid.CreateVersion7();
        await using var db = Banking();
        await db.Database.EnsureCreatedAsync();
        await using var services = Services();

        await using var scope = services.CreateAsyncScope();
        var targets = scope.ServiceProvider.GetRequiredService<ICheckoffDepositTargets>();

        var none = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await targets.ResolveSavingsProductAsync(_tenant.TenantId, "CHK:new:S", CancellationToken.None));

        Assert.Equal("Exactly one active checkoff savings product is required.", none.Message);
        Assert.Equal(
            "Exactly one active checkoff share product is required.",
            (await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await targets.ResolveShareProductAsync(_tenant.TenantId, "CHK:new:H", CancellationToken.None))).Message);

        var primary = SavingsProduct.Create("Primary", "PRI", 0, 0, true, 0, null, null, true, ActorId);
        var voluntary = SavingsProduct.Create("Voluntary", "VOL", 0, 0, true, 0, null, null, false, ActorId);
        var inactiveDefault = SavingsProduct.Create("Old default", "OLD", 0, 0, true, 0, null, null, true, ActorId);
        inactiveDefault.IsActive = false;
        var posted = Account(member, voluntary, balance: 100);
        var shares = ShareProduct.Create("Shares", "SHR", 10, 1, ActorId);
        db.AddRange(primary, voluntary, inactiveDefault, posted, shares);
        db.Add(SavingsTransaction.Create(posted.Id, SavingsTransactionType.Deposit, 100, null, "CHK:replayed:S", ActorId));
        await db.SaveChangesAsync();

        Assert.Equal(primary.Id, await targets.ResolveSavingsProductAsync(_tenant.TenantId, "CHK:new:S", CancellationToken.None));
        Assert.Equal(voluntary.Id, await targets.ResolveSavingsProductAsync(_tenant.TenantId, "CHK:replayed:S", CancellationToken.None));
        Assert.Equal(shares.Id, await targets.ResolveShareProductAsync(_tenant.TenantId, "CHK:new:H", CancellationToken.None));

        // Another tenant's reference never resolves to this tenant's products.
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await targets.ResolveSavingsProductAsync(Guid.CreateVersion7(), "CHK:replayed:S", CancellationToken.None));

        var heldShares = ShareAccount.Create(member, shares.Id, ActorId);
        heldShares.AddShares(1, 10, ActorId);
        db.Add(heldShares);
        db.Add(ShareTransaction.CreatePurchase(heldShares.Id, 1, 10, "CHK:replayed:H", null, ActorId));
        db.Add(SavingsProduct.Create("Second default", "SEC", 0, 0, true, 0, null, null, true, ActorId));
        db.Add(ShareProduct.Create("Second shares", "SH2", 10, 1, ActorId));
        await db.SaveChangesAsync();

        // Two defaults block new deductions, but a replay still posts to the product it used.
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await targets.ResolveSavingsProductAsync(_tenant.TenantId, "CHK:new:S", CancellationToken.None));

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await targets.ResolveShareProductAsync(_tenant.TenantId, "CHK:new:H", CancellationToken.None));

        Assert.Equal(voluntary.Id, await targets.ResolveSavingsProductAsync(_tenant.TenantId, "CHK:replayed:S", CancellationToken.None));
        Assert.Equal(shares.Id, await targets.ResolveShareProductAsync(_tenant.TenantId, "CHK:replayed:H", CancellationToken.None));
    }

    [Fact]
    public async Task Loan_ownership_requires_every_loan_to_belong_to_the_member_in_the_tenant()
    {
        var borrower = Guid.CreateVersion7();
        var other = Guid.CreateVersion7();
        LoanApplication first, second, foreign;

        await using (var db = Loans())
        {
            await db.Database.EnsureCreatedAsync();
            var product = LoanProduct.Create(_tenant.TenantId, "CHK", "Checkoff", null, 12, InterestMethod.Flat, 12, 100000, ActorId);
            first = LoanApplication.Create(_tenant.TenantId, "L-1", borrower, product.Id, 1000, 12, 12, InterestMethod.Flat, ActorId);
            second = LoanApplication.Create(_tenant.TenantId, "L-2", borrower, product.Id, 1000, 12, 12, InterestMethod.Flat, ActorId);
            foreign = LoanApplication.Create(_tenant.TenantId, "L-3", other, product.Id, 1000, 12, 12, InterestMethod.Flat, ActorId);
            db.AddRange(product, first, second, foreign);
            await db.SaveChangesAsync();
        }

        await using var services = Services();
        await using var scope = services.CreateAsyncScope();
        var ownership = scope.ServiceProvider.GetRequiredService<ILoanOwnershipQueries>();

        Assert.True(await ownership.AllBelongToMemberAsync(_tenant.TenantId, borrower, [first.Id, second.Id, first.Id], CancellationToken.None));
        Assert.False(await ownership.AllBelongToMemberAsync(_tenant.TenantId, borrower, [first.Id, foreign.Id], CancellationToken.None));
        Assert.False(await ownership.AllBelongToMemberAsync(_tenant.TenantId, borrower, [first.Id, Guid.CreateVersion7()], CancellationToken.None));
        Assert.False(await ownership.AllBelongToMemberAsync(Guid.CreateVersion7(), borrower, [first.Id], CancellationToken.None));
    }

    [Fact]
    public async Task Member_directory_names_members_and_checks_membership_within_the_tenant()
    {
        var otherTenant = new Tenant(Guid.CreateVersion7());
        Member ada, ben, outsider;

        await using (var db = Membership())
        {
            await db.Database.EnsureCreatedAsync();
            ada = Member.Create(_tenant.TenantId, "M-1", "Ada", "Achieng", "ada@example.test", "+254700000001", "ID1", new DateOnly(1990, 1, 1), default, ActorId);
            ben = Member.Create(_tenant.TenantId, "M-2", "Ben", "Otieno", "ben@example.test", "+254700000002", "ID2", new DateOnly(1991, 1, 1), default, ActorId);
            ben.IsNonResident = true;
            db.AddRange(ada, ben);
            await db.SaveChangesAsync();
        }

        await using (var db = Membership(otherTenant))
        {
            outsider = Member.Create(otherTenant.TenantId, "M-1", "Cy", "Wanjiru", "cy@example.test", "+254700000003", "ID3", new DateOnly(1992, 1, 1), default, ActorId);
            outsider.IsNonResident = true;
            db.Add(outsider);
            await db.SaveChangesAsync();
        }

        await using var services = Services();
        await using var scope = services.CreateAsyncScope();
        var directory = scope.ServiceProvider.GetRequiredService<IMemberDirectory>();

        var names = await directory.GetDisplayNamesAsync([ada.Id, ben.Id, ada.Id, outsider.Id, Guid.CreateVersion7()], CancellationToken.None);
        Assert.Equal(2, names.Count);
        Assert.Equal("Ada Achieng", names[ada.Id]);
        Assert.Equal("Ben Otieno", names[ben.Id]);

        Assert.True(await directory.ExistsInTenantAsync(ada.Id, _tenant.TenantId, CancellationToken.None));
        Assert.False(await directory.ExistsInTenantAsync(outsider.Id, _tenant.TenantId, CancellationToken.None));
        Assert.False(await directory.ExistsInTenantAsync(ada.Id, otherTenant.TenantId, CancellationToken.None));

        Assert.Equal([ben.Id], await directory.GetNonResidentsAsync(_tenant.TenantId, CancellationToken.None));

        var membership = scope.ServiceProvider.GetRequiredService<IMembershipUnitOfWork>();

        foreach (var status in Enum.GetValues<MemberStatus>())
        {
            var member = (await membership.MemberRepository.FindByIdAsync(ada.Id, CancellationToken.None))!;
            member.Status = status;
            await membership.MemberRepository.UpdateAsync(member, CancellationToken.None);
            await membership.CompleteAsync(CancellationToken.None);
            var expected = status is MemberStatus.Active or MemberStatus.Inactive or MemberStatus.Suspended;

            Assert.Equal(expected, await directory.CanPayInAsync(ada.Id, _tenant.TenantId, CancellationToken.None));
            Assert.False(await directory.CanPayInAsync(ada.Id, otherTenant.TenantId, CancellationToken.None));
            Assert.Equal(
                expected,
                (await directory.GetMembersWhoCanPayInAsync([ada.Id, ben.Id, outsider.Id], _tenant.TenantId, CancellationToken.None)).Contains(ada.Id));
        }
    }

    // PostgreSQL orders uuids by their bytes, which matches the ordinal order of the canonical string, not Guid.CompareTo.
    private static Guid[] InUuidOrder(IEnumerable<Guid> ids) =>
        ids.OrderBy(id => id.ToString(), StringComparer.Ordinal).ToArray();

    private static SavingsAccount Account(Guid member, SavingsProduct product, decimal balance, decimal locked = 0)
    {
        var account = SavingsAccount.Create(member, product.Id, ActorId);
        account.Balance = balance;
        account.LockedFunds = locked;
        return account;
    }
}
