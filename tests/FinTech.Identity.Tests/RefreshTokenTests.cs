using FinTech.Identity.Application.Abstractions;
using FinTech.Identity.Application.Auth;
using FinTech.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinTech.Identity.Tests;

public sealed class RefreshTokenTests
{
    [Fact]
    public async Task Refresh_returns_new_tokens_that_work()
    {
        await using var host = await IdentityTestHost.StartAsync();
        var login = await host.RegisterAndLoginAsync();

        var first = await host.SendAsync(new RefreshCommand(login.RefreshToken));
        var second = await host.SendAsync(new RefreshCommand(first.Value.RefreshToken));

        Assert.NotEqual(login.RefreshToken, first.Value.RefreshToken);
        Assert.NotEqual(login.AccessToken, first.Value.AccessToken);
        Assert.True(second.IsSuccess);
    }

    [Fact]
    public async Task Reusing_an_old_token_revokes_the_whole_family()
    {
        await using var host = await IdentityTestHost.StartAsync();
        var login = await host.RegisterAndLoginAsync();
        var refreshed = await host.SendAsync(new RefreshCommand(login.RefreshToken));

        var reuse = await host.SendAsync(new RefreshCommand(login.RefreshToken));
        var newest = await host.SendAsync(new RefreshCommand(refreshed.Value.RefreshToken));

        Assert.Equal(AuthErrors.InvalidRefreshToken, reuse.Error);
        Assert.Equal(AuthErrors.InvalidRefreshToken, newest.Error);
    }

    [Fact]
    public async Task Reuse_does_not_end_other_sessions()
    {
        await using var host = await IdentityTestHost.StartAsync();
        var phone = await host.RegisterAndLoginAsync();
        var laptop = await host.SendAsync(new LoginCommand(IdentityTestHost.Email, IdentityTestHost.Password));
        await host.SendAsync(new RefreshCommand(phone.RefreshToken));
        await host.SendAsync(new RefreshCommand(phone.RefreshToken)); // reuse

        Assert.True((await host.SendAsync(new RefreshCommand(laptop.Value.RefreshToken))).IsSuccess);
    }

    [Fact]
    public async Task Only_one_of_two_simultaneous_uses_can_save()
    {
        await using var host = await IdentityTestHost.StartAsync();
        var login = await host.RegisterAndLoginAsync();

        // The slow request has loaded the token; the fast one completes before it saves.
        var slowSaved = await host.InScopeAsync(async services =>
        {
            var ct = TestContext.Current.CancellationToken;
            var tokens = services.GetRequiredService<ITokenService>();
            var store = services.GetRequiredService<IRefreshTokenStore>();
            var token = await store.FindByHashAsync(tokens.HashRefreshToken(login.RefreshToken), ct);

            Assert.True((await host.SendAsync(new RefreshCommand(login.RefreshToken))).IsSuccess);

            store.Add(token!.Rotate("HASH", host.Clock.GetUtcNow().UtcDateTime, TimeSpan.FromDays(7)));
            return await store.TrySaveChangesAsync(ct);
        });

        Assert.False(slowSaved);
    }

    [Fact]
    public async Task Token_expires_after_seven_days()
    {
        await using var host = await IdentityTestHost.StartAsync();
        var login = await host.RegisterAndLoginAsync();

        host.Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromSeconds(1));
        var justInTime = await host.SendAsync(new RefreshCommand(login.RefreshToken));
        host.Clock.Advance(TimeSpan.FromDays(7));
        var tooLate = await host.SendAsync(new RefreshCommand(justInTime.Value.RefreshToken));

        Assert.True(justInTime.IsSuccess);
        Assert.Equal(AuthErrors.InvalidRefreshToken, tooLate.Error);
    }

    [Fact]
    public async Task Unknown_token_is_rejected()
    {
        await using var host = await IdentityTestHost.StartAsync();

        Assert.Equal(AuthErrors.InvalidRefreshToken, (await host.SendAsync(new RefreshCommand("unknown"))).Error);
    }

    [Fact]
    public async Task Logout_revokes_the_token_and_ignores_unknown_ones()
    {
        await using var host = await IdentityTestHost.StartAsync();
        var login = await host.RegisterAndLoginAsync();

        var logout = await host.SendAsync(new LogoutCommand(login.RefreshToken));
        var unknown = await host.SendAsync(new LogoutCommand("unknown"));

        Assert.True(logout.IsSuccess);
        Assert.True(unknown.IsSuccess);
        Assert.True((await host.SendAsync(new RefreshCommand(login.RefreshToken))).IsFailure);
    }

    [Fact]
    public async Task Database_contains_only_the_hash()
    {
        await using var host = await IdentityTestHost.StartAsync();
        var login = await host.RegisterAndLoginAsync();

        var stored = await host.InScopeAsync(services => services.GetRequiredService<AppIdentityDbContext>()
            .RefreshTokens.SingleAsync(TestContext.Current.CancellationToken));

        Assert.NotEqual(login.RefreshToken, stored.TokenHash);
        Assert.Matches("^[0-9A-F]{64}$", stored.TokenHash);
    }
}
