using System.Data.Common;
using FinTech.BuildingBlocks.Web.Startup;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinTech.BuildingBlocks.Tests;

public sealed class StartupRetryTests
{
    private static readonly StartupRetryOptions Fast = new()
    {
        MaxAttempts = 4,
        InitialDelay = TimeSpan.FromMilliseconds(1),
        MaxDelay = TimeSpan.FromMilliseconds(2),
    };

    [Fact]
    public async Task Database_error_is_retried_until_the_step_succeeds()
    {
        var calls = 0;

        await RunAsync(_ => ++calls < 3 ? throw new FakeDbException("database is recovering") : Task.CompletedTask);

        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task Gives_up_after_the_last_attempt_with_the_original_error()
    {
        var calls = 0;

        var error = await Assert.ThrowsAsync<FakeDbException>(() =>
            RunAsync(_ => { calls++; throw new FakeDbException("still down"); }));

        Assert.Equal(Fast.MaxAttempts, calls);
        Assert.Equal("still down", error.Message);
    }

    [Fact]
    public async Task Other_errors_fail_at_once()
    {
        var calls = 0;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            RunAsync(_ => { calls++; throw new InvalidOperationException("bug in a migration"); }));

        Assert.Equal(1, calls);
    }

    [Theory]
    [MemberData(nameof(TransientCases))]
    public void Database_errors_and_timeouts_count_as_temporary_even_when_wrapped(Exception exception) =>
        Assert.True(StartupRetry.IsTransient(exception));

    public static TheoryData<Exception> TransientCases() => new()
    {
        new FakeDbException("x"),
        new TimeoutException(),
        new InvalidOperationException("wrapped", new FakeDbException("x")),
        new AggregateException(new ArgumentException(), new FakeDbException("x")),
    };

    [Fact]
    public void Cancellation_is_not_temporary() =>
        Assert.False(StartupRetry.IsTransient(new OperationCanceledException("stop", new FakeDbException("x"))));

    [Fact]
    public void Delay_doubles_from_two_seconds_and_stops_at_thirty()
    {
        var options = new StartupRetryOptions();

        double[] expected = [2, 4, 8, 16, 30, 30, 30];

        var delays = Enumerable.Range(1, 7).Select(attempt => StartupRetry.DelayFor(attempt, options).TotalSeconds);

        Assert.Equal(expected, delays);
    }

    [Fact]
    public async Task Shutdown_stops_the_wait_between_attempts()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var slow = Fast with { InitialDelay = TimeSpan.FromMinutes(5), MaxDelay = TimeSpan.FromMinutes(5) };

        var run = StartupRetry.RunAsync(
            "test step",
            _ => { cts.Cancel(); throw new FakeDbException("down"); },
            NullLogger.Instance,
            slow,
            cancellationToken: cts.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
    }

    private static Task RunAsync(Func<CancellationToken, Task> step) =>
        StartupRetry.RunAsync("test step", step, NullLogger.Instance, Fast, cancellationToken: TestContext.Current.CancellationToken);

    private sealed class FakeDbException(string message) : DbException(message);
}
