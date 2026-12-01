using LS.Application.Features.Cutover.OpeningBalances.Commands;
using LS.Application.Features.Cutover.OpeningBalances.Services;
using LS.Domain.Features.Cutover.Contracts;
using LS.Domain.Features.Cutover.Entities;
using LS.Domain.Features.Cutover.Enums;
using LS.Domain.Shared.Contracts.Common;
using NSubstitute;
using System.Linq.Expressions;

namespace LS.Tests.Unit.Features.Cutover;

public class ApproveOpeningBalanceBatchTests
{
    private readonly ICutoverUnitOfWork _uow = Substitute.For<ICutoverUnitOfWork>();
    private readonly ICurrentActorProvider _actor = Substitute.For<ICurrentActorProvider>();
    private readonly OpeningBalanceBatch _batch;
    private readonly List<OpeningBalanceRow> _rows;

    public ApproveOpeningBalanceBatchTests()
    {
        _actor.ActorId.Returns("checker");
        _batch = new OpeningBalanceBatch
        {
            TenantId = Guid.CreateVersion7(), Cutoff = DateTimeOffset.UtcNow, MappingVersion = "V1", PreparedBy = "maker",
            CreatedBy = "maker", Status = OpeningBalanceBatchStatus.Validated
        };
        _rows =
        [
            new OpeningBalanceRow { BatchId = _batch.Id, RowNumber = 1, SourceRowId = "TB-1", Kind = OpeningBalanceRowKind.LedgerLine, AccountCode = "BANK", Debit = 10, CreatedBy = "maker" },
            new OpeningBalanceRow { BatchId = _batch.Id, RowNumber = 2, SourceRowId = "TB-2", Kind = OpeningBalanceRowKind.LedgerLine, AccountCode = "SURPLUS", Credit = 10, CreatedBy = "maker" }
        ];
        _batch.ContentHash = OpeningBalanceContentHash.Compute(_batch, _rows);

        _uow.OpeningBalanceBatchRepository.FindByIdAsync(_batch.Id, Arg.Any<CancellationToken>()).Returns(_batch);
        _uow.OpeningBalanceRowRepository
            .ListAsync(Arg.Any<Func<IQueryable<OpeningBalanceRow>, IQueryable<OpeningBalanceRow>>>(), Arg.Any<CancellationToken>())
            .Returns(_ => _rows);
    }

    [Fact]
    public async Task A_clean_dry_run_is_approved_by_an_independent_checker()
    {
        var result = await Handle();

        Assert.True(result.IsSuccess);
        Assert.Equal((OpeningBalanceBatchStatus.Approved, "checker"), (_batch.Status, _batch.ApprovedBy));
        await _uow.Received(1).CompleteAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_preparer_cannot_approve()
    {
        _actor.ActorId.Returns("maker");

        Assert.False((await Handle()).IsSuccess);
        Assert.Equal(OpeningBalanceBatchStatus.Validated, _batch.Status);
    }

    [Fact]
    public async Task Rows_changed_after_the_dry_run_block_approval()
    {
        _rows[0].Debit = 11;

        Assert.False((await Handle()).IsSuccess);
        Assert.Equal(OpeningBalanceBatchStatus.Validated, _batch.Status);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public async Task Exceptions_or_control_differences_block_approval(int exceptions, int differences)
    {
        _batch.ExceptionCount = exceptions;
        _batch.ControlDifferenceCount = differences;

        Assert.False((await Handle()).IsSuccess);
        await _uow.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_staged_batch_or_a_second_opened_book_cannot_be_approved()
    {
        _batch.Status = OpeningBalanceBatchStatus.Staged;
        Assert.False((await Handle()).IsSuccess);

        _batch.Status = OpeningBalanceBatchStatus.Validated;
        _uow.OpeningBalanceBatchRepository
            .FirstOrDefaultAsync(Arg.Any<Expression<Func<OpeningBalanceBatch, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new OpeningBalanceBatch { MappingVersion = "V0", PreparedBy = "x", CreatedBy = "x", Status = OpeningBalanceBatchStatus.Posted });
        Assert.False((await Handle()).IsSuccess);
        await _uow.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    private Task<LS.SharedKernel.Dtos.Common.AppResponse<bool>> Handle() =>
        new ApproveOpeningBalanceBatchCommandHandler(_uow, _actor).Handle(new ApproveOpeningBalanceBatchCommand(_batch.Id), CancellationToken.None);
}
