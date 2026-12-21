using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using FluentValidation;
using FluentValidation.Results;

namespace FinTech.BuildingBlocks.Application.Behaviors;

/// <summary>
/// Runs all validators of a request. If any fails, the handler is never called and the
/// caller gets a <see cref="ValidationError"/> result; no exception is thrown.
/// </summary>
internal sealed class ValidationBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
    where TRequest : IRequest<TResult>
    where TResult : Result, IFailureFactory<TResult>
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;

    public ValidationBehavior(IEnumerable<IValidator<TRequest>> validators) => _validators = validators;

    public async Task<TResult> HandleAsync(
        TRequest request, Func<Task<TResult>> next, CancellationToken cancellationToken)
    {
        List<ValidationFailure> failures = [];

        // One at a time: validators may share a scoped dependency that is not thread-safe (DbContext).
        foreach (var validator in _validators)
        {
            var validation = await validator.ValidateAsync(request, cancellationToken);
            failures.AddRange(validation.Errors);
        }

        if (failures.Count == 0)
        {
            return await next();
        }

        var errors = failures
            .GroupBy(failure => failure.PropertyName, failure => failure.ErrorMessage)
            .ToDictionary(group => group.Key, group => group.Distinct().ToArray());

        return TResult.FromError(new ValidationError(errors));
    }
}
