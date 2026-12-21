using FinTech.BuildingBlocks.Application;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using Microsoft.Extensions.DependencyInjection;

namespace FinTech.BuildingBlocks.Tests;

/// <summary>Goes through the real dispatcher, so registration and order are covered as well.</summary>
public sealed class ValidationBehaviorTests : IAsyncDisposable
{
    private readonly ServiceProvider _provider = new ServiceCollection()
        .AddLogging()
        .AddSingleton<CallLog>()
        .AddCqrs(typeof(ValidationBehaviorTests).Assembly)
        .BuildServiceProvider();

    private IDispatcher Dispatcher => _provider.GetRequiredService<IDispatcher>();

    private List<string> Calls => _provider.GetRequiredService<CallLog>().Calls;

    [Fact]
    public async Task Valid_request_reaches_the_handler()
    {
        var result = await Dispatcher.SendAsync(new OpenAccount("Alice", "EUR"), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(["handler"], Calls);
    }

    [Fact]
    public async Task Invalid_request_returns_errors_of_all_validators_and_skips_the_handler()
    {
        var result = await Dispatcher.SendAsync(new OpenAccount("", "EURO"), TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        var errors = Assert.IsType<ValidationError>(result.Error).Errors;
        Assert.Equal(["Owner is required.", "Owner is too short."], errors["Owner"]);
        Assert.Equal(["Currency must have 3 letters."], errors["Currency"]);
        Assert.Empty(Calls);
    }

    [Fact]
    public async Task Invalid_command_without_response_returns_a_plain_failed_result()
    {
        var result = await Dispatcher.SendAsync(new CloseAccount(""), TestContext.Current.CancellationToken);

        Assert.IsType<ValidationError>(result.Error);
        Assert.Empty(Calls);
    }

    [Fact]
    public async Task Request_without_validators_reaches_the_handler()
    {
        var result = await Dispatcher.SendAsync(new GetBalance(""), TestContext.Current.CancellationToken);

        Assert.Equal("Account.NotFound", result.Error.Code);
    }

    public ValueTask DisposeAsync() => _provider.DisposeAsync();
}
