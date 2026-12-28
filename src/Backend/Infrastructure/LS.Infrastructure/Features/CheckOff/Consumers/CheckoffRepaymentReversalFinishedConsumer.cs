using LS.Application.Features.CheckOff.Jobs;
using LS.Application.Features.Loans.IntegrationEvents;
using LS.Infrastructure.Contracts.Implementations.Common;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Infrastructure.Features.CheckOff.Consumers;

public sealed class CheckoffRepaymentReversalFinishedConsumer(IServiceScopeFactory scopeFactory) : IConsumer<CheckoffRepaymentReversalFinished>
{
    public async Task Consume(ConsumeContext<CheckoffRepaymentReversalFinished> context)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundExecutionContext>()
            .Initialize(context.Message.TenantId, context.Message.DecidedBy);

        var job = ActivatorUtilities.CreateInstance<CheckoffReversalJob>(scope.ServiceProvider);
        await job.ResumeAsync(context.Message.ReceiptNumber, context.Message.Refusal, context.CancellationToken);
    }
}
