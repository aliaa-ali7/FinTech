using FinTech.Identity.Application.Auth;
using FinTech.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinTech.Identity.Tests;

public sealed class RegisterAndLoginTests
{
    [Fact]
    public async Task New_user_is_a_customer_and_can_be_read_back()
    {
        await using var host = await IdentityTestHost.StartAsync();

        var id = (await host.RegisterAsync()).Value;
        var user = (await host.SendAsync(new GetCurrentUserQuery(id))).Value;

        Assert.Equal(IdentityTestHost.Email, user.Email);
        Assert.Equal(["Customer"], user.Roles);
        Assert.Equal(host.Clock.GetUtcNow().UtcDateTime, user.CreatedAtUtc);
        Assert.Equal(DateTimeKind.Utc, user.CreatedAtUtc.Kind);
    }

    [Fact]
    public async Task Same_email_in_other_case_is_a_conflict()
    {
        await using var host = await IdentityTestHost.StartAsync();
        await host.RegisterAsync();

        var result = await host.RegisterAsync(IdentityTestHost.Email.ToUpperInvariant());

        Assert.Equal(AuthErrors.EmailTaken, result.Error);
    }

    [Fact]
    public async Task Unknown_user_is_not_found()
    {
        await using var host = await IdentityTestHost.StartAsync();

        Assert.Equal(AuthErrors.UserNotFound, (await host.SendAsync(new GetCurrentUserQuery(Guid.NewGuid()))).Error);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_return_the_same_error()
    {
        await using var host = await IdentityTestHost.StartAsync();
        await host.RegisterAsync();

        var wrongPassword = await host.SendAsync(new LoginCommand(IdentityTestHost.Email, "Wrong1234!"));
        var unknownEmail = await host.SendAsync(new LoginCommand("nobody@example.com", "Wrong1234!"));

        Assert.Equal(AuthErrors.InvalidCredentials, wrongPassword.Error);
        Assert.Equal(wrongPassword.Error, unknownEmail.Error);
    }

    [Fact]
    public async Task Fifth_failure_locks_the_account_without_saying_so()
    {
        await using var host = await IdentityTestHost.StartAsync();
        await host.RegisterAsync();

        await FailLoginAsync(host, times: 5);
        var correctPassword = await host.SendAsync(new LoginCommand(IdentityTestHost.Email, IdentityTestHost.Password));

        Assert.Equal(AuthErrors.InvalidCredentials, correctPassword.Error);
        Assert.True(await host.InScopeAsync(services => services.GetRequiredService<AppIdentityDbContext>()
            .Users.AnyAsync(user => user.LockoutEnd != null, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task Successful_login_resets_the_failure_count()
    {
        await using var host = await IdentityTestHost.StartAsync();
        await host.RegisterAsync();

        for (var round = 0; round < 2; round++)
        {
            await FailLoginAsync(host, times: 4);
            var login = await host.SendAsync(new LoginCommand(IdentityTestHost.Email, IdentityTestHost.Password));
            Assert.True(login.IsSuccess);
        }
    }

    private static async Task FailLoginAsync(IdentityTestHost host, int times)
    {
        for (var i = 0; i < times; i++)
        {
            await host.SendAsync(new LoginCommand(IdentityTestHost.Email, "Wrong1234!"));
        }
    }
}
