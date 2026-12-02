using MassTransit;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace LS.Infrastructure.Logging;

public class LoggingConsumeFilter<T>(ILogger<LoggingConsumeFilter<T>> logger) : IFilter<ConsumeContext<T>> where T : class
{
    public async Task Send(ConsumeContext<T> context, IPipe<ConsumeContext<T>> next)
    {
        ArgumentNullException.ThrowIfNull(context);

        var messageType = typeof(T).Name;
        var messageId = context.MessageId?.ToString() ?? "unknown";
        // The bus retries in memory (MessageRetryPolicy), so the attempt lives on the retry context, not in a header.
        var retryCount = context.GetRetryAttempt();

        var isRedelivered = false;
        if (context.Headers.TryGetHeader("MT-Redelivered", out var isRedeliveredValue) &&
            isRedeliveredValue is not null)
        {
            _ = bool.TryParse(isRedeliveredValue.ToString(), out isRedelivered);
        }

        var stopwatch = Stopwatch.StartNew();

        try
        {
            ArgumentNullException.ThrowIfNull(next);

            await next.Send(context).ConfigureAwait(false);

            stopwatch.Stop();

        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            MessageBusLogDefinitions.LogConsumeFailure(
                logger,
                messageType,
                messageId,
                stopwatch.ElapsedMilliseconds,
                retryCount + 1,
                isRedelivered,
                ex.Message,
                ex);

            throw;
        }
    }

    public void Probe(ProbeContext context)
    {
        context.CreateFilterScope("loggingFilter");
    }
}
