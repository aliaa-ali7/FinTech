using System.Data.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FinTech.BuildingBlocks.Web.Startup;

/// <summary>How long a startup step keeps retrying. Defaults: 10 attempts, 2s doubling to 30s, about 3 minutes in all.</summary>
public sealed record StartupRetryOptions
{
    public int MaxAttempts { get; init; } = 10;
    public TimeSpan InitialDelay { get; init; } = TimeSpan.FromSeconds(2);
    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(30);
}

/// <summary>
/// Runs a startup step (such as a database migration) again with exponential backoff while the
/// failure looks temporary: the database is unreachable or still recovering. Anything else, and
/// the last attempt, fails at once, so a real bug still stops the service with its own error.
/// </summary>
public static class StartupRetry
{
    public static Task RetryOnStartupAsync(
        this WebApplication app,
        string operation,
        Func<CancellationToken, Task> step,
        StartupRetryOptions? options = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(
            operation,
            step,
            app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(StartupRetry).FullName!),
            options,
            app.Services.GetService<TimeProvider>() ?? TimeProvider.System,
            cancellationToken);

    public static async Task RunAsync(
        string operation,
        Func<CancellationToken, Task> step,
        ILogger logger,
        StartupRetryOptions? options = null,
        TimeProvider? timeProvider = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new StartupRetryOptions();
        timeProvider ??= TimeProvider.System;
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxAttempts, 1);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await step(cancellationToken);
                if (attempt > 1)
                {
                    logger.LogInformation("{Operation} succeeded on attempt {Attempt}", operation, attempt);
                }

                return;
            }
            catch (Exception exception) when (attempt < options.MaxAttempts && IsTransient(exception))
            {
                var delay = DelayFor(attempt, options);
                // Type and message only: the full stack trace is kept for the failure that ends startup.
                logger.LogWarning(
                    "{Operation} failed on attempt {Attempt} of {MaxAttempts} ({ErrorType}: {ErrorMessage}). Retrying in {Delay}",
                    operation, attempt, options.MaxAttempts, exception.GetType().Name, exception.Message, delay);

                await Task.Delay(delay, timeProvider, cancellationToken);
            }
        }
    }

    /// <summary>2s, 4s, 8s, 16s, then capped at <see cref="StartupRetryOptions.MaxDelay"/>.</summary>
    public static TimeSpan DelayFor(int attempt, StartupRetryOptions options)
    {
        var factor = Math.Pow(2, Math.Min(attempt - 1, 30));
        return TimeSpan.FromTicks((long)Math.Min(options.InitialDelay.Ticks * factor, options.MaxDelay.Ticks));
    }

    /// <summary>
    /// A database error or a timeout anywhere in the chain. SqlException is a DbException, and EF
    /// sometimes wraps it (for example in RetryLimitExceededException), so inner exceptions count too.
    /// </summary>
    public static bool IsTransient(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case OperationCanceledException:
                    return false;
                case DbException or TimeoutException:
                    return true;
                case AggregateException aggregate when aggregate.InnerExceptions.Any(IsTransient):
                    return true;
            }
        }

        return false;
    }
}
