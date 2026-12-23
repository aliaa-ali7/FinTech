using FinTech.BuildingBlocks.Web.Correlation;
using FinTech.BuildingBlocks.Web.ErrorHandling;
using FinTech.BuildingBlocks.Web.Logging;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace FinTech.BuildingBlocks.Web;

/// <summary>
/// Everything each host (4 APIs and the gateway) needs, behind two calls.
/// </summary>
public static class ServiceDefaultsExtensions
{
    internal const string HealthPath = "/health";

    public static WebApplicationBuilder AddServiceDefaults(this WebApplicationBuilder builder)
    {
        builder.AddStructuredLogging();
        builder.Services.AddCorrelationIdForwarding();
        builder.Services.AddGlobalErrorHandling();
        builder.Services.AddHealthChecks();

        return builder;
    }

    public static WebApplication UseServiceDefaults(this WebApplication app)
    {
        // Order matters. Correlation id first, so all logs have it. Request logging wraps error
        // handling, so it records the final status code (e.g. 500) and not the raw exception.
        app.UseCorrelationId();
        app.UseRequestLogging();
        app.UseGlobalErrorHandling();

        app.MapHealthChecks(HealthPath);

        return app;
    }
}
