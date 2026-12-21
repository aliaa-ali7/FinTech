using FinTech.BuildingBlocks.Results;

namespace FinTech.BuildingBlocks.Application.Messaging;

/// <summary>
/// Sends a command or query through the pipeline behaviors to its single handler.
/// </summary>
public interface IDispatcher
{
    Task<TResult> SendAsync<TResult>(IRequest<TResult> request, CancellationToken cancellationToken = default)
        where TResult : Result, IFailureFactory<TResult>;
}
