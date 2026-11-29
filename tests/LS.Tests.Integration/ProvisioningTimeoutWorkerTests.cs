using LS.Infrastructure.Features.ControlPlane.Provisioning;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace LS.Tests.Integration;

public sealed class ProvisioningTimeoutWorkerTests
{
    [Fact]
    public async Task Worker_completes_when_stopped_while_waiting_for_the_next_sweep()
    {
        var clock = new PausedTimeProvider();
        using var worker = new ProvisioningTimeoutWorker(
            Substitute.For<IServiceScopeFactory>(),
            clock,
            NullLogger<ProvisioningTimeoutWorker>.Instance);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        await worker.StartAsync(CancellationToken.None);
        await clock.TimerCreated.Task.WaitAsync(timeout.Token);
        await worker.StopAsync(timeout.Token);

        var execution = Assert.IsAssignableFrom<Task>(worker.ExecuteTask);
        Assert.True(execution.IsCompletedSuccessfully, $"Worker finished with status {execution.Status}.");
    }

    private sealed class PausedTimeProvider : TimeProvider
    {
        public TaskCompletionSource TimerCreated { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            TimerCreated.TrySetResult();
            return timer;
        }
    }
}
