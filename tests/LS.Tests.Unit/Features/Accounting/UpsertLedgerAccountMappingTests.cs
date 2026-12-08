using LS.Application.Features.Accounting.Services;
using LS.Application.Features.Loans.LoanProducts;
using LS.Application.Features.Banking.Ledger;
using LS.Application.Features.Accounting.Commands;
using LS.Application.Features.Accounting.Validators.UpsertLedgerAccountMapping;
using LS.Domain.Features.Accounting.Contracts;
using LS.Domain.Features.Accounting.Entities;
using LS.Domain.Features.Accounting.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Accounting.Dtos;
using NSubstitute;
using System.Linq.Expressions;

namespace LS.Tests.Unit.Features.Accounting;

public class UpsertLedgerAccountMappingTests
{
    private readonly Guid _tenantId = Guid.CreateVersion7();
    private readonly IAccountingUnitOfWork _uow = Substitute.For<IAccountingUnitOfWork>();
    private readonly ICurrentTenantProvider _tenantProvider = Substitute.For<ICurrentTenantProvider>();
    private readonly ICurrentActorProvider _actorProvider = Substitute.For<ICurrentActorProvider>();
    private readonly LedgerSubjectCatalog _catalog;
    private readonly UpsertLedgerAccountMappingCommandValidator _validator;

    public UpsertLedgerAccountMappingTests()
    {
        _tenantProvider.TenantId.Returns(_tenantId);
        _actorProvider.ActorId.Returns("finance-user");
        _catalog = new LedgerSubjectCatalog([new LoanLedgerSubjects(), new BankingLedgerSubjects()]);

        _validator = new(_catalog);
    }

    [Fact]
    public void Product_mapping_requires_the_product_identity()
    {
        var request = new UpsertLedgerAccountMappingRequest { Subject = LoanLedgerSubjects.LoanProduct, ControlGlAccountId = Guid.CreateVersion7() };

        Assert.False(_validator.Validate(new UpsertLedgerAccountMappingCommand(request)).IsValid);
    }

    [Fact]
    public void Default_channel_takes_no_subject_identity()
    {
        var request = new UpsertLedgerAccountMappingRequest
        {
            Subject = LedgerAccountSubjects.DefaultPaymentChannel,
            SubjectId = Guid.CreateVersion7(),
            ControlGlAccountId = Guid.CreateVersion7()
        };

        Assert.False(_validator.Validate(new UpsertLedgerAccountMappingCommand(request)).IsValid);
    }

    [Theory]
    [InlineData("loan_product")]
    [InlineData("PRODUCT")]
    [InlineData("")]
    public void Unknown_subject_is_rejected(string subject)
    {
        var request = new UpsertLedgerAccountMappingRequest { Subject = subject, SubjectId = Guid.CreateVersion7(), ControlGlAccountId = Guid.CreateVersion7() };

        Assert.False(_validator.Validate(new UpsertLedgerAccountMappingCommand(request)).IsValid);
    }

    [Fact]
    public void Share_product_cannot_have_an_interest_account()
    {
        var request = new UpsertLedgerAccountMappingRequest
        {
            Subject = BankingLedgerSubjects.ShareProduct,
            SubjectId = Guid.CreateVersion7(),
            ControlGlAccountId = Guid.CreateVersion7(),
            InterestGlAccountId = Guid.CreateVersion7()
        };

        Assert.False(_validator.Validate(new UpsertLedgerAccountMappingCommand(request)).IsValid);
    }

    [Fact]
    public async Task Loan_product_maps_asset_control_and_revenue_interest()
    {
        var asset = Account(AccountType.Asset);
        var revenue = Account(AccountType.Revenue);
        Accounts(asset, revenue);
        var productId = Guid.CreateVersion7();

        var result = await Handle(LoanLedgerSubjects.LoanProduct, productId, asset.Id, revenue.Id);

        Assert.True(result.IsSuccess);
        await _uow.LedgerAccountMappingRepository.Received(1).CreateAsync(
            Arg.Is<LedgerAccountMapping>(m => m.Subject == LoanLedgerSubjects.LoanProduct && m.SubjectId == productId
                && m.ControlGlAccountId == asset.Id && m.InterestGlAccountId == revenue.Id && m.TenantId == _tenantId),
            Arg.Any<CancellationToken>());

        await _uow.Received(1).CompleteAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Default_channel_is_stored_against_the_empty_identity()
    {
        var asset = Account(AccountType.Asset);
        Accounts(asset);

        var result = await Handle(LedgerAccountSubjects.DefaultPaymentChannel, null, asset.Id, null);

        Assert.True(result.IsSuccess);
        await _uow.LedgerAccountMappingRepository.Received(1).CreateAsync(
            Arg.Is<LedgerAccountMapping>(m => m.SubjectId == Guid.Empty && m.ControlGlAccountId == asset.Id),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("LOAN_PRODUCT", AccountType.Liability)]
    [InlineData("SAVINGS_PRODUCT", AccountType.Asset)]
    [InlineData("SHARE_PRODUCT", AccountType.Liability)]
    [InlineData("DEFAULT_PAYMENT_CHANNEL", AccountType.Revenue)]
    public async Task Control_account_of_the_wrong_type_is_rejected(string subject, AccountType wrongType)
    {
        var account = Account(wrongType);
        Accounts(account);

        var result = await Handle(subject, _catalog.Get(subject).IsTenantWide ? null : Guid.CreateVersion7(), account.Id, null);

        Assert.False(result.IsSuccess);
        await AssertNothingWritten();
    }

    [Fact]
    public async Task Interest_account_of_the_wrong_type_is_rejected()
    {
        var asset = Account(AccountType.Asset);
        var expense = Account(AccountType.Expense);
        Accounts(asset, expense);

        var result = await Handle(LoanLedgerSubjects.LoanProduct, Guid.CreateVersion7(), asset.Id, expense.Id);

        Assert.False(result.IsSuccess);
        await AssertNothingWritten();
    }

    [Fact]
    public async Task Inactive_or_foreign_control_account_is_rejected()
    {
        var inactive = Account(AccountType.Asset);
        inactive.IsActive = false;
        Accounts(inactive);

        Assert.False((await Handle(LoanLedgerSubjects.LoanProduct, Guid.CreateVersion7(), inactive.Id, null)).IsSuccess);
        Assert.False((await Handle(LoanLedgerSubjects.LoanProduct, Guid.CreateVersion7(), Guid.CreateVersion7(), null)).IsSuccess);
        await AssertNothingWritten();
    }

    [Fact]
    public async Task Existing_mapping_is_updated_in_place()
    {
        var asset = Account(AccountType.Asset);
        Accounts(asset);
        var existing = new LedgerAccountMapping
        {
            TenantId = _tenantId,
            Subject = LedgerAccountSubjects.DefaultPaymentChannel,
            SubjectId = Guid.Empty,
            ControlGlAccountId = Guid.CreateVersion7(),
            CreatedBy = "seed"
        };

        _uow.LedgerAccountMappingRepository
            .FirstOrDefaultAsync(Arg.Any<Expression<Func<LedgerAccountMapping, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(existing);

        var result = await Handle(LedgerAccountSubjects.DefaultPaymentChannel, null, asset.Id, null);

        Assert.True(result.IsSuccess);
        Assert.Equal(asset.Id, existing.ControlGlAccountId);
        Assert.Equal("finance-user", existing.UpdatedBy);
        await _uow.LedgerAccountMappingRepository.Received(1).UpdateAsync(existing, Arg.Any<CancellationToken>());
        await _uow.LedgerAccountMappingRepository.DidNotReceive().CreateAsync(Arg.Any<LedgerAccountMapping>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void No_two_subjects_share_a_code() => Assert.Equal(_catalog.All.Count, _catalog.All.Select(subject => subject.Code).Distinct(StringComparer.Ordinal).Count());

    private Task<AppResponse<Guid>> Handle(string subject, Guid? subjectId, Guid controlId, Guid? interestId) =>
        new UpsertLedgerAccountMappingCommandHandler(_uow, _catalog, _tenantProvider, _actorProvider).Handle(
            new UpsertLedgerAccountMappingCommand(new UpsertLedgerAccountMappingRequest
            {
                Subject = subject,
                SubjectId = subjectId,
                ControlGlAccountId = controlId,
                InterestGlAccountId = interestId
            }),
            CancellationToken.None);

    private async Task AssertNothingWritten()
    {
        await _uow.LedgerAccountMappingRepository.DidNotReceive().CreateAsync(Arg.Any<LedgerAccountMapping>(), Arg.Any<CancellationToken>());
        await _uow.LedgerAccountMappingRepository.DidNotReceive().UpdateAsync(Arg.Any<LedgerAccountMapping>(), Arg.Any<CancellationToken>());
        await _uow.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    private void Accounts(params Account[] accounts) =>
        _uow.AccountRepository
            .ListAsync(Arg.Any<Func<IQueryable<Account>, IQueryable<Account>>>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => callInfo.Arg<Func<IQueryable<Account>, IQueryable<Account>>>()(accounts.AsQueryable()).ToList());

    private Account Account(AccountType type) =>
        LS.Domain.Features.Accounting.Entities.Account.Create(_tenantId, $"{(int)type}000", type.ToString(), type, null, "seed");
}
