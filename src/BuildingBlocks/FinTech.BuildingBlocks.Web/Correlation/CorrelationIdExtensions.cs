using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace FinTech.BuildingBlocks.Web.Correlation;

public static class CorrelationIdExtensions
{
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app) =>
        app.UseMiddleware<CorrelationIdMiddleware>();

    public static string? GetCorrelationId(this HttpContext context) =>
        context.Items[CorrelationIdMiddleware.HeaderName] as string;
}
