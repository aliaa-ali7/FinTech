using FinTech.BuildingBlocks.Application;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using Microsoft.Extensions.DependencyInjection;

namespace FinTech.BuildingBlocks.Tests;

public sealed class DispatcherTests
{
    [Fact]
    public async Task Command_with_response_reaches_its_handler()
    {
        await using var provider = BuildProvider();

        var result = await SendAsync(provider, new OpenAccount("Alice", "EUR"));

        Assert.True(result.IsSuccess);
        Assert.Equal("account-of-Alice", result.Value);
    }

    [Fact]
    public async Task Command_without_response_reaches_its_handler()
    {
        await using var provider = BuildProvider();

        var result = await SendAsync(provider, new CloseAccount("1"));

        Assert.True(result.IsSuccess);
        Assert.Equal(["handler"], provider.GetRequiredService<CallLog>().Calls);
    }

    [Fact]
    public async Task Query_returns_the_handlers_error()
    {
        await using var provider = BuildProvider();

        var result = await SendAsync(provider, new GetBalance("1"));

        Assert.True(result.IsFailure);
        Assert.Equal("Account.NotFound", result.Error.Code);
    }

    [Fact]
    public async Task Cancellation_token_is_passed_to_the_handler()
    {
        await using var provider = BuildProvider();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.CreateScope().ServiceProvider.GetRequiredService<IDispatcher>()
                .SendAsync(new OpenAccount("Alice", "EUR"), new CancellationToken(canceled: true)));
    }

    [Fact]
    public async Task Missing_handler_throws()
    {
        await using var provider = BuildProvider();

        await Assert.ThrowsAsync<InvalidOperationException>(() => SendAsync(provider, new Unhandled()));
    }

    [Fact]
    public async Task Behaviors_run_in_registration_order_around_the_handler()
    {
        await using var provider = BuildProvider(services => services
            .AddScoped(typeof(IPipelineBehavior<,>), typeof(OuterBehavior<,>))
            .AddScoped(typeof(IPipelineBehavior<,>), typeof(InnerBehavior<,>)));

        await SendAsync(provider, new CloseAccount("1"));

        Assert.Equal(
            ["outer:before", "inner:before", "handler", "inner:after", "outer:after"],
            provider.GetRequiredService<CallLog>().Calls);
    }

    [Fact]
    public void Scanning_the_same_assembly_twice_registers_handlers_once()
    {
        var services = new ServiceCollection();
        var assembly = typeof(DispatcherTests).Assembly;

        services.AddCqrs(assembly).AddCqrs(assembly);

        Assert.Single(services, s => s.ServiceType == typeof(IRequestHandler<CloseAccount, Result>));
    }

    [Fact]
    public void Two_handlers_for_one_request_fail_at_startup()
    {
        var services = new ServiceCollection();
        services.AddScoped<IRequestHandler<CloseAccount, Result>, OtherCloseHandler<int>>();

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.AddCqrs(typeof(DispatcherTests).Assembly));

        Assert.Contains("CloseAccount has more than one handler", exception.Message);
    }

    private static ServiceProvider BuildProvider(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging().AddSingleton<CallLog>().AddCqrs(typeof(DispatcherTests).Assembly);
        configure?.Invoke(services);
        return services.BuildServiceProvider(validateScopes: true);
    }

    private static async Task<TResult> SendAsync<TResult>(ServiceProvider provider, IRequest<TResult> request)
        where TResult : Result, IFailureFactory<TResult>
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IDispatcher>()
            .SendAsync(request, TestContext.Current.CancellationToken);
    }

    // Generic so that assembly scanning skips it.
    private sealed class OtherCloseHandler<T> : ICommandHandler<CloseAccount>
    {
        public Task<Result> HandleAsync(CloseAccount request, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());
    }

    private abstract class RecordingBehavior<TRequest, TResult>(CallLog log, string name)
        : IPipelineBehavior<TRequest, TResult>
        where TRequest : IRequest<TResult>
        where TResult : Result, IFailureFactory<TResult>
    {
        public async Task<TResult> HandleAsync(
            TRequest request, Func<Task<TResult>> next, CancellationToken cancellationToken)
        {
            log.Calls.Add($"{name}:before");
            var result = await next();
            log.Calls.Add($"{name}:after");
            return result;
        }
    }

    private sealed class OuterBehavior<TRequest, TResult>(CallLog log)
        : RecordingBehavior<TRequest, TResult>(log, "outer")
        where TRequest : IRequest<TResult>
        where TResult : Result, IFailureFactory<TResult>;

    private sealed class InnerBehavior<TRequest, TResult>(CallLog log)
        : RecordingBehavior<TRequest, TResult>(log, "inner")
        where TRequest : IRequest<TResult>
        where TResult : Result, IFailureFactory<TResult>;
}
