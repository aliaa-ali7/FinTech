using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using FinTech.BuildingBlocks.Results;
using FinTech.BuildingBlocks.Web;
using FinTech.BuildingBlocks.Web.ProblemMapping;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace FinTech.BuildingBlocks.Tests;

/// <summary>
/// Real middleware pipeline in memory: Result mapping, exception handling and correlation id.
/// </summary>
public sealed class ServiceDefaultsTests
{
    private const string CorrelationHeader = "X-Correlation-ID";

    [Theory]
    [InlineData(ErrorType.Validation, HttpStatusCode.BadRequest)]
    [InlineData(ErrorType.Unauthorized, HttpStatusCode.Unauthorized)]
    [InlineData(ErrorType.Forbidden, HttpStatusCode.Forbidden)]
    [InlineData(ErrorType.NotFound, HttpStatusCode.NotFound)]
    [InlineData(ErrorType.Conflict, HttpStatusCode.Conflict)]
    [InlineData(ErrorType.Unavailable, HttpStatusCode.ServiceUnavailable)]
    [InlineData(ErrorType.Failure, HttpStatusCode.InternalServerError)]
    public async Task Failed_result_becomes_problem_details(ErrorType type, HttpStatusCode expected)
    {
        await using var app = await StartAsync(app =>
            app.MapGet("/test", () => Result.Failure(new Error("Some.Code", "Some message", type)).ToHttpResult()));

        using var response = await GetAsync(app);
        var problem = await ReadProblemAsync(response);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal((int)expected, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("title").GetString()));
        Assert.Equal("Some message", problem.GetProperty("detail").GetString());
        Assert.Equal("Some.Code", problem.GetProperty("errorCode").GetString());
        Assert.Equal(CorrelationIdOf(response), problem.GetProperty("correlationId").GetString());
    }

    [Fact]
    public async Task Validation_error_lists_messages_per_property()
    {
        var error = new ValidationError(new Dictionary<string, string[]> { ["Owner"] = ["Owner is required."] });
        await using var app = await StartAsync(app =>
            app.MapGet("/test", () => Result.Failure<string>(error).ToHttpResult()));

        using var response = await GetAsync(app);
        var problem = await ReadProblemAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Owner is required.", problem.GetProperty("errors").GetProperty("Owner")[0].GetString());
        Assert.Equal(CorrelationIdOf(response), problem.GetProperty("correlationId").GetString());
    }

    [Fact]
    public async Task Successful_results_become_200_or_204()
    {
        await using var app = await StartAsync(app =>
        {
            app.MapGet("/test", () => Result.Success(42).ToHttpResult());
            app.MapGet("/empty", () => Result.Success().ToHttpResult());
        });

        using var withValue = await GetAsync(app);
        using var empty = await GetAsync(app, path: "/empty");

        Assert.Equal(HttpStatusCode.OK, withValue.StatusCode);
        Assert.Equal("42", await withValue.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.NoContent, empty.StatusCode);
    }

    [Theory]
    [InlineData("Production", false)]
    [InlineData("Staging", false)]
    [InlineData("Development", true)]
    public async Task Exception_details_are_only_exposed_in_development(string environment, bool exposed)
    {
        await using var app = await StartAsync(
            app => app.MapGet("/test", string () => throw new InvalidOperationException("secret detail")), environment);

        using var response = await GetAsync(app);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(exposed, body.Contains("secret detail"));
        Assert.False(string.IsNullOrEmpty(CorrelationIdOf(response)));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task Malformed_request_is_400_not_500(string environment)
    {
        await using var app = await StartAsync(app => app.MapGet("/test", (int number) => number), environment);

        using var response = await GetAsync(app, path: "/test?number=abc");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(400, (await ReadProblemAsync(response)).GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Unknown_route_returns_problem_details()
    {
        await using var app = await StartAsync(_ => { });

        using var response = await GetAsync(app);

        Assert.Equal(404, (await ReadProblemAsync(response)).GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Valid_correlation_id_is_reused()
    {
        await using var app = await StartAsync(_ => { });

        using var response = await GetAsync(app, "/health", "abc-123");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("abc-123", CorrelationIdOf(response));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("has spaces <script>")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")] // 65 characters
    public async Task Missing_or_unsafe_correlation_id_is_replaced(string? incoming)
    {
        await using var app = await StartAsync(_ => { });

        using var response = await GetAsync(app, "/health", incoming);

        Assert.True(Guid.TryParseExact(CorrelationIdOf(response), "N", out _));
    }

    [Fact]
    public async Task Request_and_exception_logs_are_enriched()
    {
        var sink = new MemorySink();
        await using var app = await StartAsync(
            app => app.MapGet("/test", string () => throw new InvalidOperationException("boom")), sink: sink);

        using var response = await GetAsync(app, correlationId: "abc-123");

        var entries = sink.Events.Where(e => PropertyOf(e, "CorrelationId") == "abc-123").ToList();
        Assert.Single(entries, e => e.Exception is InvalidOperationException);
        Assert.Single(entries, e => PropertyOf(e, "StatusCode") == "500");
        Assert.All(entries, e => Assert.False(string.IsNullOrEmpty(PropertyOf(e, "ServiceName"))));
        Assert.All(entries, e => Assert.Equal("Production", PropertyOf(e, "Environment")));
    }

    [Fact]
    public async Task Successful_health_checks_are_not_logged()
    {
        var sink = new MemorySink();
        await using var app = await StartAsync(_ => { }, sink: sink);

        using var response = await GetAsync(app, "/health", "abc-123");

        Assert.DoesNotContain(sink.Events, e => PropertyOf(e, "CorrelationId") == "abc-123");
    }

    private static string? PropertyOf(LogEvent logEvent, string name) =>
        (logEvent.Properties.GetValueOrDefault(name) as ScalarValue)?.Value?.ToString();

    private sealed class MemorySink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();

        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }

    private static async Task<WebApplication> StartAsync(
        Action<WebApplication> map, string environment = "Production", ILogEventSink? sink = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.Configuration["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Warning"; // as in appsettings.json
        builder.AddServiceDefaults();
        if (sink is not null)
        {
            builder.Services.AddSingleton(sink);
        }

        var app = builder.Build();
        app.UseServiceDefaults();
        map(app);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static async Task<HttpResponseMessage> GetAsync(
        WebApplication app, string path = "/test", string? correlationId = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (correlationId is not null)
        {
            request.Headers.Add(CorrelationHeader, correlationId);
        }

        return await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static string? CorrelationIdOf(HttpResponseMessage response) =>
        response.Headers.GetValues(CorrelationHeader).Single();

    private static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return JsonDocument.Parse(json).RootElement;
    }
}
