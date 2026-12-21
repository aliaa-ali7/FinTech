using FinTech.BuildingBlocks.Results;

namespace FinTech.BuildingBlocks.Application.Messaging;

/// <summary>
/// Common shape of commands and queries, so the dispatcher and behaviors are written once.
/// Use <see cref="ICommand"/>, <see cref="ICommand{TResponse}"/> or <see cref="IQuery{TResponse}"/>
/// in application code.
/// </summary>
public interface IRequest<TResult>
    where TResult : Result, IFailureFactory<TResult>;

/// <summary>Changes state and returns no data.</summary>
public interface ICommand : IRequest<Result>;

/// <summary>Changes state and returns a small piece of data, such as a new id.</summary>
public interface ICommand<TResponse> : IRequest<Result<TResponse>>;

/// <summary>Reads data and never changes state.</summary>
public interface IQuery<TResponse> : IRequest<Result<TResponse>>;
