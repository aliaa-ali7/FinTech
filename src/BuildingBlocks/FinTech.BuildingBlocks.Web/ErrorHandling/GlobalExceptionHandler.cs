using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FinTech.BuildingBlocks.Web.ErrorHandling;

/// <summary>
/// Last line of defence for unexpected exceptions: logs them once and returns ProblemDetails.
/// Expected failures use Result and never get here.
/// </summary>
internal sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetails;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(
        IProblemDetailsService problemDetails, IHostEnvironment environment, ILogger<GlobalExceptionHandler> logger)
    {
        _problemDetails = problemDetails;
        _environment = environment;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // Thrown by ASP.NET Core for malformed requests (e.g. invalid JSON): the client's fault, not ours.
        var badRequest = exception as BadHttpRequestException;
        var statusCode = badRequest?.StatusCode ?? StatusCodes.Status500InternalServerError;

        _logger.Log(
            badRequest is null ? LogLevel.Error : LogLevel.Warning,
            exception,
            "Unhandled exception for {RequestMethod} {RequestPath}",
            httpContext.Request.Method,
            httpContext.Request.Path);

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Detail = badRequest is null ? "An unexpected error occurred." : "The request is malformed.",
        };

        if (_environment.IsDevelopment())
        {
            problem.Extensions["exception"] = exception.ToString();
        }

        httpContext.Response.StatusCode = statusCode;
        await _problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });

        // Handled even if no body was written (client does not accept JSON): the status code is set.
        return true;
    }
}
