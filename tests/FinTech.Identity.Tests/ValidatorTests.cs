using FinTech.BuildingBlocks.Results;
using FinTech.Identity.Application.Auth;

namespace FinTech.Identity.Tests;

public sealed class ValidatorTests
{
    [Theory]
    [InlineData("", "Passw0rd!", "Alice", "Smith", "Email")]
    [InlineData("not-an-email", "Passw0rd!", "Alice", "Smith", "Email")]
    [InlineData("a@b.com", "", "Alice", "Smith", "Password")]
    [InlineData("a@b.com", "Sh0rt!", "Alice", "Smith", "Password")]
    [InlineData("a@b.com", "passw0rd!", "Alice", "Smith", "Password")]
    [InlineData("a@b.com", "PASSW0RD!", "Alice", "Smith", "Password")]
    [InlineData("a@b.com", "Password!", "Alice", "Smith", "Password")]
    [InlineData("a@b.com", "Passw0rdd", "Alice", "Smith", "Password")]
    [InlineData("a@b.com", "Passw0rd!", "", "Smith", "FirstName")]
    [InlineData("a@b.com", "Passw0rd!", "Alice", null, "LastName")]
    public async Task Invalid_registration_reports_only_the_wrong_field(
        string email, string password, string firstName, string? lastName, string expectedField)
    {
        await using var host = await IdentityTestHost.StartAsync();

        var result = await host.SendAsync(new RegisterCommand(email, password, firstName, lastName!));

        var error = Assert.IsType<ValidationError>(result.Error);
        Assert.Equal([expectedField], error.Errors.Keys);
    }

    [Fact]
    public async Task Missing_login_refresh_and_logout_fields_are_validation_errors()
    {
        await using var host = await IdentityTestHost.StartAsync();

        var login = Assert.IsType<ValidationError>((await host.SendAsync(new LoginCommand("", ""))).Error);
        Assert.Equal(["Email", "Password"], login.Errors.Keys.Order());
        Assert.IsType<ValidationError>((await host.SendAsync(new RefreshCommand(""))).Error);
        Assert.IsType<ValidationError>((await host.SendAsync(new LogoutCommand(null!))).Error);
    }
}
