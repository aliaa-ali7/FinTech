using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace FinTech.BuildingBlocks.Web.Correlation;

/// <summary>
/// Reuses the caller's X-Correlation-ID or creates one, adds it to every log entry of the
/// request, and returns it in the response.
/// </summary>
internal sealed class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-ID";

    private const int MaxLength = 64;

    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].ToString();
        var correlationId = IsValid(incoming) ? incoming : Guid.CreateVersion7().ToString("N");

        context.Items[HeaderName] = correlationId;

        // Lets a proxy (the gateway) forward a newly created id to the next service.
        context.Request.Headers[HeaderName] = correlationId;

        // Set just before sending: the exception handler clears headers that were set earlier.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await _next(context);
        }
    }

    // The header is untrusted input that ends up in logs, so limit its size and characters.
    private static bool IsValid(string value) =>
        value.Length is > 0 and <= MaxLength &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
}
