using FinTech.BuildingBlocks.Results;

namespace FinTech.BuildingBlocks.Application.Messaging;

/// <summary>
/// Wraps every handler (decorator). Call <c>next</c> to continue, or return early to short-circuit.
/// </summary>
public interface IPipelineBehavior<in TRequest, TResult>
    where TRequest : IRequest<TResult>
    where TResult : Result, IFailureFactory<TResult>
{
    Task<TResult> HandleAsync(TRequest request, Func<Task<TResult>> next, CancellationToken cancellationToken);
}
