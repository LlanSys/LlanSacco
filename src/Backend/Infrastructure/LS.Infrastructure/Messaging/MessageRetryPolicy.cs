using LS.Application.Exceptions;
using LS.Domain.Exceptions;
using MassTransit;

namespace LS.Infrastructure.Messaging;

/// <summary>
/// The bus-wide in-memory retry policy. Consumers that must act on the final attempt (for example, to record a
/// dead letter) use <see cref="IsFinalAttempt"/> so they stay in step with the configured limit.
/// </summary>
public static class MessageRetryPolicy
{
    /// <summary>Retries after the first delivery attempt.</summary>
    public const int RetryLimit = 5;

    public static void Configure(IRetryConfigurator retry)
    {
        ArgumentNullException.ThrowIfNull(retry);

        retry.Exponential(
            retryLimit: RetryLimit,
            minInterval: TimeSpan.FromSeconds(2),
            maxInterval: TimeSpan.FromMinutes(2),
            intervalDelta: TimeSpan.FromSeconds(10));

        ConfigureExceptions(retry);
    }

    /// <summary>The exceptions that are retried or never retried, shared by every transport.</summary>
    public static void ConfigureExceptions(IRetryConfigurator retry)
    {
        ArgumentNullException.ThrowIfNull(retry);

        retry.Handle<EmailServiceException>();
        retry.Handle<TimeoutException>();
        retry.Handle<HttpRequestException>();
        retry.Handle<Npgsql.NpgsqlException>();

        retry.Ignore<ArgumentException>();
        retry.Ignore<InvalidEmailAddressException>();
        retry.Ignore<DomainException>();
    }

    /// <summary>
    /// The current attempt is the last one the retry policy will make for this message. Uses the retry attempt
    /// (0 on first delivery, n on the nth retry); MassTransit's retry count lags it by one.
    /// </summary>
    public static bool IsFinalAttempt(ConsumeContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.GetRetryAttempt() >= RetryLimit;
    }
}
