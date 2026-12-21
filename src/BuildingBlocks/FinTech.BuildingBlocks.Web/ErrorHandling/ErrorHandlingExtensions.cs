using FinTech.BuildingBlocks.Web.Correlation;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace FinTech.BuildingBlocks.Web.ErrorHandling;

public static class ErrorHandlingExtensions
{
    public static IServiceCollection AddGlobalErrorHandling(this IServiceCollection services)
    {
        // Every ProblemDetails carries the correlation id, so a user can quote it to support.
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
            context.ProblemDetails.Extensions["correlationId"] = context.HttpContext.GetCorrelationId());

        return services.AddExceptionHandler<GlobalExceptionHandler>();
    }

    public static IApplicationBuilder UseGlobalErrorHandling(this IApplicationBuilder app)
    {
        app.UseExceptionHandler();

        // Gives empty error responses (e.g. unknown route) a ProblemDetails body too.
        return app.UseStatusCodePages();
    }
}
