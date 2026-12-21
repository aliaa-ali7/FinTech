using FinTech.BuildingBlocks.Results;

namespace FinTech.Identity.Application.Abstractions;

/// <summary>Port to the user store (implemented with ASP.NET Core Identity).</summary>
public interface IUserAccounts
{
    /// <summary>Creates a user with the Customer role and returns its id.</summary>
    Task<Result<Guid>> CreateAsync(
        string email, string password, string firstName, string lastName, CancellationToken cancellationToken);

    /// <summary>
    /// Checks the password and counts failures for lockout. Unknown email, wrong password and
    /// locked account all return the same error.
    /// </summary>
    Task<Result<UserAccount>> CheckCredentialsAsync(string email, string password);

    Task<UserAccount?> FindAsync(Guid userId);
}

public sealed record UserAccount(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    DateTime CreatedAtUtc,
    IReadOnlyList<string> Roles);
