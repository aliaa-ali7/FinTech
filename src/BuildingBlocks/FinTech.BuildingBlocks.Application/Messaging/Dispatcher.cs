using System.Collections.Concurrent;
using FinTech.BuildingBlocks.Results;
using Microsoft.Extensions.DependencyInjection;

namespace FinTech.BuildingBlocks.Application.Messaging;

internal sealed class Dispatcher : IDispatcher
{
    // The caller only knows IRequest<TResult>; the invoker restores the concrete request type.
    // Reflection runs once per request type, then the (stateless) invoker is reused.
    private static readonly ConcurrentDictionary<(Type Request, Type Result), object> _invokers = new();

    private readonly IServiceProvider _serviceProvider;

    public Dispatcher(IServiceProvider serviceProvider) => _serviceProvider = serviceProvider;

    public Task<TResult> SendAsync<TResult>(IRequest<TResult> request, CancellationToken cancellationToken = default)
        where TResult : Result, IFailureFactory<TResult>
    {
        ArgumentNullException.ThrowIfNull(request);

        var invoker = (Invoker<TResult>)_invokers.GetOrAdd(
            (request.GetType(), typeof(TResult)),
            static key => Activator.CreateInstance(
                typeof(Invoker<,>).MakeGenericType(key.Request, key.Result))!);

        return invoker.InvokeAsync(request, _serviceProvider, cancellationToken);
    }

    private abstract class Invoker<TResult>
        where TResult : Result, IFailureFactory<TResult>
    {
        public abstract Task<TResult> InvokeAsync(
            IRequest<TResult> request, IServiceProvider services, CancellationToken cancellationToken);
    }

    private sealed class Invoker<TRequest, TResult> : Invoker<TResult>
        where TRequest : IRequest<TResult>
        where TResult : Result, IFailureFactory<TResult>
    {
        public override Task<TResult> InvokeAsync(
            IRequest<TResult> request, IServiceProvider services, CancellationToken cancellationToken)
        {
            var typedRequest = (TRequest)request;
            var handler = services.GetRequiredService<IRequestHandler<TRequest, TResult>>();

            // Wrap from the inside out, so the first registered behavior ends up outermost.
            var behaviors = services.GetServices<IPipelineBehavior<TRequest, TResult>>().ToArray();
            Func<Task<TResult>> pipeline = () => handler.HandleAsync(typedRequest, cancellationToken);

            for (var i = behaviors.Length - 1; i >= 0; i--)
            {
                var behavior = behaviors[i];
                var next = pipeline;
                pipeline = () => behavior.HandleAsync(typedRequest, next, cancellationToken);
            }

            return pipeline();
        }
    }
}
