using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Shared.Branches.Contracts.Interfaces;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using LS.SharedKernel.Features.Shared.Common.Enums;
using NSubstitute;
using System.Linq.Expressions;

namespace LS.Tests.Unit.Features.Accounting;

public class LedgerServiceTests
{
    private readonly IAccountingUnitOfWork _uow = Substitute.For<IAccountingUnitOfWork>();
    private readonly ICurrentTenantProvider _tenantProvider = Substitute.For<ICurrentTenantProvider>();
    private readonly IBranchDirectory _branches = Substitute.For<IBranchDirectory>();

    public LedgerServiceTests()
    {
        _tenantProvider.TenantId.Returns(Guid.CreateVersion7());
        _branches.FindUnusableAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        _uow.ExecuteInTransactionAsync(Arg.Any<Func<Task<AppResponse<Guid>>>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<Task<AppResponse<Guid>>>>()());
    }

    [Theory]
    [InlineData("2025-12-31T20:59:59Z", false)] // a second before midnight in Kenya
    [InlineData("2025-12-31T21:00:00Z", true)]
    public async Task Nothing_is_posted_on_a_locked_day(string moment, bool posted)
    {
        _uow.AccountRepository.CountAsync(Arg.Any<Expression<Func<Account, bool>>>(), Arg.Any<CancellationToken>()).Returns(2);
        _uow.LedgerLockRepository.GetLockedThroughAsync(Arg.Any<CancellationToken>()).Returns(new DateOnly(2025, 12, 31));

        var result = await new LedgerService(_uow, _tenantProvider, _branches).PostJournalAsync(
            "REF-001",
            "Test journal",
            DateTimeOffset.Parse(moment, System.Globalization.CultureInfo.InvariantCulture),
            [new() { AccountId = Guid.CreateVersion7(), Debit = 100 }, new() { AccountId = Guid.CreateVersion7(), Credit = 100 }],
            ICurrentActorProvider.SystemActor);

        Assert.Equal(posted, result.IsSuccess);
        await _uow.JournalRepository.Received(posted ? 1 : 0).CreateAsync(Arg.Any<Journal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Balanced_journal_is_saved_once()
    {
        _uow.AccountRepository.CountAsync(Arg.Any<Expression<Func<Account, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(2);

        var service = new LedgerService(_uow, _tenantProvider, _branches);
        var result = await service.PostJournalAsync(
            "REF-001",
            "Test journal",
            DateTimeOffset.UtcNow,
            [new() { AccountId = Guid.CreateVersion7(), Debit = 100 }, new() { AccountId = Guid.CreateVersion7(), Credit = 100 }],
            ICurrentActorProvider.SystemActor);

        Assert.True(result.IsSuccess);
        Assert.NotEqual(Guid.Empty, result.Data);
        await _uow.JournalRepository.Received(1).CreateAsync(Arg.Any<Journal>(), Arg.Any<CancellationToken>());
        await _uow.ReceivedWithAnyArgs(1).ExecuteInTransactionAsync<AppResponse<Guid>>(default!, default);
    }

    [Fact]
    public async Task A_journal_entered_by_staff_waits_for_approval()
    {
        _uow.AccountRepository.CountAsync(Arg.Any<Expression<Func<Account, bool>>>(), Arg.Any<CancellationToken>()).Returns(2);

        var result = await new LedgerService(_uow, _tenantProvider, _branches).SubmitJournalAsync(
            "JV-001",
            "Accrued audit fee",
            DateTimeOffset.UtcNow,
            [new() { AccountId = Guid.CreateVersion7(), Debit = 100 }, new() { AccountId = Guid.CreateVersion7(), Credit = 100 }],
            "accountant");

        Assert.True(result.IsSuccess, result.Error?.Message);
        await _uow.JournalRepository.Received(1).CreateAsync(
            Arg.Is<Journal>(j => j.Status == JournalStatus.PendingApproval && j.CreatedBy == "accountant"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_system_posting_reaches_the_books_at_once()
    {
        _uow.AccountRepository.CountAsync(Arg.Any<Expression<Func<Account, bool>>>(), Arg.Any<CancellationToken>()).Returns(2);

        await new LedgerService(_uow, _tenantProvider, _branches).PostJournalAsync(
            "SAV-001",
            "Deposit",
            DateTimeOffset.UtcNow,
            [new() { AccountId = Guid.CreateVersion7(), Debit = 100 }, new() { AccountId = Guid.CreateVersion7(), Credit = 100 }],
            ICurrentActorProvider.SystemActor);

        await _uow.JournalRepository.Received(1).CreateAsync(
            Arg.Is<Journal>(j => j.Status == JournalStatus.Posted),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("unbalanced", ErrorType.BusinessRule)]
    [InlineData("zero", ErrorType.BusinessRule)]
    [InlineData("negative", ErrorType.Validation)]
    [InlineData("both-sides", ErrorType.Validation)]
    [InlineData("missing-account", ErrorType.NotFound)]
    public async Task Expected_journal_rejection_does_not_stage_or_commit_a_write(string scenario, ErrorType expected)
    {
        var id = Guid.CreateVersion7();
        CreateJournalEntryRequest[] entries = scenario switch
        {
            "unbalanced" => [new() { AccountId = id, Debit = 100 }, new() { AccountId = id, Credit = 90 }],
            "zero" => [],
            "negative" => [new() { AccountId = id, Debit = -100 }, new() { AccountId = id, Credit = -100 }],
            "both-sides" => [new() { AccountId = id, Debit = 100, Credit = 100 }],
            _ => [new() { AccountId = id, Debit = 100 }, new() { AccountId = Guid.CreateVersion7(), Credit = 100 }]
        };

        var service = new LedgerService(_uow, _tenantProvider, _branches);
        var result = await service.PostJournalAsync(
            "REF-001",
            "Test journal",
            DateTimeOffset.UtcNow,
            entries,
            ICurrentActorProvider.SystemActor);

        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error?.Type);

        if (expected == ErrorType.Validation)
        {
            Assert.Contains(nameof(CreateJournalRequest.Entries), result.Error!.ValidationErrors!);
        }

        await _uow.JournalRepository.DidNotReceiveWithAnyArgs().CreateAsync(default!);
        await _uow.DidNotReceiveWithAnyArgs().ExecuteInTransactionAsync<AppResponse<Guid>>(default!, default);
    }

    [Fact]
    public async Task A_line_with_an_inactive_or_unknown_branch_is_refused()
    {
        var inactive = Guid.CreateVersion7();
        _uow.AccountRepository.CountAsync(Arg.Any<Expression<Func<Account, bool>>>(), Arg.Any<CancellationToken>()).Returns(2);
        _branches.FindUnusableAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([inactive]);

        var result = await new LedgerService(_uow, _tenantProvider, _branches).SubmitJournalAsync(
            "REF-BR-1",
            "Branch journal",
            DateTimeOffset.UtcNow,
            [
                new() { AccountId = Guid.CreateVersion7(), Debit = 100, BranchId = inactive },
                new() { AccountId = Guid.CreateVersion7(), Credit = 100 }
            ],
            "preparer");

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.BusinessRule, result.Error?.Type);
        await _uow.JournalRepository.DidNotReceive().CreateAsync(Arg.Any<Journal>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Lines_without_a_branch_do_not_consult_the_branch_directory()
    {
        _uow.AccountRepository.CountAsync(Arg.Any<Expression<Func<Account, bool>>>(), Arg.Any<CancellationToken>()).Returns(2);

        var result = await new LedgerService(_uow, _tenantProvider, _branches).PostJournalAsync(
            "REF-BR-2",
            "No branch",
            DateTimeOffset.UtcNow,
            [new() { AccountId = Guid.CreateVersion7(), Debit = 100 }, new() { AccountId = Guid.CreateVersion7(), Credit = 100 }],
            ICurrentActorProvider.SystemActor);

        Assert.True(result.IsSuccess);
        await _branches.DidNotReceive().FindUnusableAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }
}
