using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Events;

namespace FinTech.BuildingBlocks.Web.Logging;

public static class LoggingExtensions
{
    private const string ConsoleTemplate =
        "[{Timestamp:HH:mm:ss} {Level:u3}] [{CorrelationId}] {SourceContext}: {Message:lj}{NewLine}{Exception}";

    /// <summary>
    /// Structured logging to the console and, when Seq:ServerUrl is configured, to Seq.
    /// Levels come from the "Serilog" configuration section.
    /// </summary>
    public static WebApplicationBuilder AddStructuredLogging(this WebApplicationBuilder builder)
    {
        builder.Services.AddSerilog(
            (services, logger) =>
            {
                logger
                    .ReadFrom.Configuration(builder.Configuration)
                    .ReadFrom.Services(services) // sinks and enrichers registered in DI
                    .Enrich.FromLogContext()
                    .Enrich.WithProperty("ServiceName", builder.Environment.ApplicationName)
                    .Enrich.WithProperty("Environment", builder.Environment.EnvironmentName)
                    .WriteTo.Console(outputTemplate: ConsoleTemplate);

                var seqUrl = builder.Configuration["Seq:ServerUrl"];
                if (!string.IsNullOrWhiteSpace(seqUrl))
                {
                    // Sends in the background; the service keeps working if Seq is down.
                    logger.WriteTo.Seq(seqUrl);
                }
            },
            preserveStaticLogger: true);

        return builder;
    }

    /// <summary>One summary log entry per HTTP request instead of several framework ones.</summary>
    public static IApplicationBuilder UseRequestLogging(this IApplicationBuilder app) =>
        app.UseSerilogRequestLogging(options =>
        {
            // The default is the static Log.Logger, which we do not use: entries would be lost.
            options.Logger = app.ApplicationServices.GetRequiredService<ILogger>();
            options.GetLevel = GetLevel;
        });

    private static LogEventLevel GetLevel(HttpContext context, double elapsedMs, Exception? exception)
    {
        if (exception is not null || context.Response.StatusCode >= StatusCodes.Status500InternalServerError)
        {
            return LogEventLevel.Error;
        }

        // Docker calls /health every few seconds; successful checks would bury the real traffic.
        return context.Request.Path.StartsWithSegments(ServiceDefaultsExtensions.HealthPath)
            ? LogEventLevel.Verbose
            : LogEventLevel.Information;
    }
}
