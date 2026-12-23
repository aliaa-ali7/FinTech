using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinTech.BuildingBlocks.Web;
using FinTech.BuildingBlocks.Web.Authentication;
using FinTech.Identity.API.Endpoints;
using FinTech.Identity.Application.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Net.Http.Headers;

namespace FinTech.Identity.Tests;

/// <summary>The refresh token cookie, through the real auth endpoints over HTTP.</summary>
public sealed class AuthCookieTests
{
    [Fact]
    public async Task Login_sets_a_locked_down_cookie_and_keeps_the_refresh_token_out_of_the_body()
    {
        await using var api = await AuthApi.StartAsync();

        using var response = await api.LoginAsync();
        var cookie = RefreshCookie(response);
        using var body = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(string.IsNullOrEmpty(cookie.Value.Value));
        Assert.True(cookie.HttpOnly);
        Assert.True(cookie.Secure);
        Assert.Equal(Microsoft.Net.Http.Headers.SameSiteMode.Strict, cookie.SameSite);
        Assert.Equal("/api/auth", cookie.Path.Value);
        Assert.InRange(cookie.Expires!.Value, DateTimeOffset.UtcNow.AddDays(7).AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(7));
        Assert.False(string.IsNullOrEmpty(body.RootElement.GetProperty("accessToken").GetString()));
        Assert.False(body.RootElement.TryGetProperty("refreshToken", out _));
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Refresh_reads_the_cookie_and_rotates_it()
    {
        await using var api = await AuthApi.StartAsync();
        using var login = await api.LoginAsync();
        var first = RefreshCookie(login).Value.Value!;

        using var refresh = await api.PostAsync("/api/auth/refresh", first);
        var second = RefreshCookie(refresh).Value.Value!;
        using var body = await ReadJsonAsync(refresh);
        using var reuse = await api.PostAsync("/api/auth/refresh", first);

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        Assert.NotEqual(first, second);
        Assert.False(string.IsNullOrEmpty(body.RootElement.GetProperty("accessToken").GetString()));
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode); // each refresh token works once
    }

    [Fact]
    public async Task Refresh_ignores_a_token_in_the_body()
    {
        await using var api = await AuthApi.StartAsync();
        using var login = await api.LoginAsync();
        var token = RefreshCookie(login).Value.Value!;

        using var response = await api.Client.PostAsJsonAsync(
            "/api/auth/refresh", new { refreshToken = token }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Failed_refresh_clears_the_cookie()
    {
        await using var api = await AuthApi.StartAsync();

        using var response = await api.PostAsync("/api/auth/refresh", "unknown");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        AssertCleared(RefreshCookie(response));
    }

    [Fact]
    public async Task Logout_ends_the_session_and_clears_the_cookie()
    {
        await using var api = await AuthApi.StartAsync();
        using var login = await api.LoginAsync();
        var token = RefreshCookie(login).Value.Value!;

        using var logout = await api.PostAsync("/api/auth/logout", token);
        using var refresh = await api.PostAsync("/api/auth/refresh", token);
        using var withoutCookie = await api.PostAsync("/api/auth/logout", cookie: null);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        AssertCleared(RefreshCookie(logout));
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, withoutCookie.StatusCode);
    }

    private static SetCookieHeaderValue RefreshCookie(HttpResponseMessage response) =>
        SetCookieHeaderValue.ParseList(response.Headers.GetValues(HeaderNames.SetCookie).ToList())
            .Single(cookie => cookie.Name == RefreshTokenCookie.Name);

    // Deleting is done by sending the same cookie, empty and already expired, on the same path.
    private static void AssertCleared(SetCookieHeaderValue cookie)
    {
        Assert.True(string.IsNullOrEmpty(cookie.Value.Value));
        Assert.True(cookie.Expires < DateTimeOffset.UtcNow);
        Assert.Equal("/api/auth", cookie.Path.Value);
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response) =>
        await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);

    /// <summary>The auth endpoints with the service defaults, on a test server.</summary>
    private sealed class AuthApi : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly WebApplication _app;

        private AuthApi(SqliteConnection connection, WebApplication app)
        {
            _connection = connection;
            _app = app;
            Client = app.GetTestClient();
        }

        public HttpClient Client { get; }

        public static async Task<AuthApi> StartAsync()
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            await connection.OpenAsync(TestContext.Current.CancellationToken);

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Configuration.AddInMemoryCollection(IdentityTestHost.Settings);
            builder.AddServiceDefaults();
            builder.AddJwtAuthentication();
            IdentityTestHost.AddIdentityServices(builder.Services, builder.Configuration, connection, new TestClock());

            var app = builder.Build();
            app.UseServiceDefaults();
            app.UseJwtAuthentication();
            app.MapAuthEndpoints();

            await IdentityTestHost.CreateDatabaseAsync(app.Services);
            await app.StartAsync(TestContext.Current.CancellationToken);
            return new AuthApi(connection, app);
        }

        public async Task<HttpResponseMessage> LoginAsync()
        {
            var ct = TestContext.Current.CancellationToken;
            using var register = await Client.PostAsJsonAsync(
                "/api/auth/register",
                new RegisterCommand(IdentityTestHost.Email, IdentityTestHost.Password, "Alice", "Smith"),
                ct);
            Assert.Equal(HttpStatusCode.Created, register.StatusCode);

            return await Client.PostAsJsonAsync(
                "/api/auth/login", new LoginCommand(IdentityTestHost.Email, IdentityTestHost.Password), ct);
        }

        public async Task<HttpResponseMessage> PostAsync(string path, string? cookie)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path);
            if (cookie is not null)
            {
                request.Headers.Add(HeaderNames.Cookie, $"{RefreshTokenCookie.Name}={cookie}");
            }

            return await Client.SendAsync(request, TestContext.Current.CancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await _app.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
