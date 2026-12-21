using System.Diagnostics;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using Microsoft.Extensions.Logging;

namespace FinTech.BuildingBlocks.Application.Behaviors;

/// <summary>
/// Logs name, duration and outcome of every request. The payload is deliberately not logged:
/// it can contain passwords, IBANs and other personal data.
/// </summary>
internal sealed class LoggingBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
    where TRequest : IRequest<TResult>
    where TResult : Result, IFailureFactory<TResult>
{
    private static readonly string _requestName = typeof(TRequest).Name;

    private readonly ILogger<LoggingBehavior<TRequest, TResult>> _logger;

    public LoggingBehavior(ILogger<LoggingBehavior<TRequest, TResult>> logger) => _logger = logger;

    public async Task<TResult> HandleAsync(
        TRequest request, Func<Task<TResult>> next, CancellationToken cancellationToken)
    {
        var startedAt = Stopwatch.GetTimestamp();
        TResult result;

        try
        {
            result = await next();
        }
        catch (Exception exception)
        {
            // Only the type is logged here; the global exception handler logs the full exception once.
            _logger.LogWarning(
                "Request {RequestName} threw {ExceptionType} after {ElapsedMs:0.000} ms",
                _requestName, exception.GetType().Name, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);
            throw;
        }

        var elapsedMs = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;

        if (result.IsSuccess)
        {
            _logger.LogInformation(
                "Request {RequestName} succeeded in {ElapsedMs:0.000} ms", _requestName, elapsedMs);
        }
        else
        {
            _logger.LogWarning(
                "Request {RequestName} failed in {ElapsedMs:0.000} ms with {ErrorType} error {ErrorCode}",
                _requestName, elapsedMs, result.Error.Type, result.Error.Code);
        }

        return result;
    }
}
