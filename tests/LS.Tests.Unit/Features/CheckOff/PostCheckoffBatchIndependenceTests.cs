using System.Linq.Expressions;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.CheckOff.Commands.Batches;
using LS.Application.Features.CheckOff.IntegrationEvents;
using LS.Domain.Features.CheckOff.Contracts;
using LS.Domain.Features.CheckOff.Entities;
using LS.Domain.Features.CheckOff.Enums;
using LS.Domain.Shared.Contracts.Common;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.Common.Enums;
using NSubstitute;

namespace LS.Tests.Unit.Features.CheckOff;

public class PostCheckoffBatchIndependenceTests
{
    private readonly ICheckOffUnitOfWork _uow = Substitute.For<ICheckOffUnitOfWork>();
    private readonly ICurrentTenantProvider _tenant = Substitute.For<ICurrentTenantProvider>();
    private readonly ICurrentActorProvider _actor = Substitute.For<ICurrentActorProvider>();
    private readonly IContextEventPublisher<ICheckOffUnitOfWork> _publisher = Substitute.For<IContextEventPublisher<ICheckOffUnitOfWork>>();
    private readonly CheckoffBatch _batch;

    public PostCheckoffBatchIndependenceTests()
    {
        var tenantId = Guid.CreateVersion7();
        _tenant.TenantId.Returns(tenantId);
        _batch = CheckoffBatch.Create(tenantId, Guid.CreateVersion7(), "SYN-BATCH", DateTime.UtcNow, 100, "uploader");
        _batch.Status = CheckoffBatchStatus.Validated;
        _batch.UpdatedBy = "validator";
        _uow.CheckoffBatchRepository
            .FirstOrDefaultAsync(Arg.Any<Expression<Func<CheckoffBatch, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(_batch);

        _uow.ExecuteInTransactionAsync(Arg.Any<Func<Task<AppResponse<bool>>>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<Task<AppResponse<bool>>>>()());
    }

    [Theory]
    [InlineData("uploader")]
    [InlineData("VALIDATOR")]
    public async Task Whoever_prepared_the_batch_cannot_post_it(string poster)
    {
        _actor.ActorId.Returns(poster);

        var result = await Handle();

        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
        Assert.Equal(CheckoffBatchStatus.Validated, _batch.Status);
        await _publisher.DidNotReceiveWithAnyArgs().PublishAsync<CheckoffPostingRequested>(default!, default);
    }

    [Fact]
    public async Task An_independent_officer_posts_the_batch()
    {
        _actor.ActorId.Returns("finance-manager");

        var result = await Handle();

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(CheckoffBatchStatus.Posting, _batch.Status);
        await _publisher.Received(1).PublishAsync(
            Arg.Is<CheckoffPostingRequested>(x => x.BatchId == _batch.Id && x.ActorId == "finance-manager"),
            Arg.Any<CancellationToken>());
    }

    private Task<AppResponse<bool>> Handle() =>
        new PostCheckoffBatchCommandHandler(_uow, _publisher, _tenant, _actor)
            .Handle(new PostCheckoffBatchCommand(_batch.Id), CancellationToken.None);
}
