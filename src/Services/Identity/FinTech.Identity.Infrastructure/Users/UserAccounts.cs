using FinTech.BuildingBlocks.Results;
using FinTech.BuildingBlocks.Security;
using FinTech.Identity.Application.Abstractions;
using FinTech.Identity.Application.Auth;
using FinTech.Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinTech.Identity.Infrastructure.Users;

internal sealed class UserAccounts : IUserAccounts
{
    // Hash of a random password; see SpendHashingTime.
    private static readonly string _dummyHash =
        new PasswordHasher<ApplicationUser>().HashPassword(null!, Guid.NewGuid().ToString());

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppIdentityDbContext _dbContext;
    private readonly TimeProvider _clock;
    private readonly ILogger<UserAccounts> _logger;

    public UserAccounts(
        UserManager<ApplicationUser> userManager,
        AppIdentityDbContext dbContext,
        TimeProvider clock,
        ILogger<UserAccounts> logger)
    {
        _userManager = userManager;
        _dbContext = dbContext;
        _clock = clock;
        _logger = logger;
    }

    public async Task<Result<Guid>> CreateAsync(
        string email, string password, string firstName, string lastName, CancellationToken cancellationToken)
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = firstName,
            LastName = lastName,
            CreatedAtUtc = _clock.GetUtcNow().UtcDateTime,
        };

        // User and role are saved separately; the transaction prevents a user without a role.
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var created = await _userManager.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                return ToError(created);
            }
        }
        catch (DbUpdateException)
        {
            // Two registrations at the same moment both pass the duplicate check; the unique index stops one.
            await transaction.RollbackAsync(cancellationToken);
            if (await _userManager.FindByEmailAsync(email) is not null)
            {
                return AuthErrors.EmailTaken;
            }

            throw;
        }

        var inRole = await _userManager.AddToRoleAsync(user, Roles.Customer);
        if (!inRole.Succeeded)
        {
            throw new InvalidOperationException($"Could not assign the {Roles.Customer} role: {inRole}");
        }

        await transaction.CommitAsync(cancellationToken);
        return user.Id;
    }

    public async Task<Result<UserAccount>> CheckCredentialsAsync(string email, string password)
    {
        var user = await _userManager.FindByEmailAsync(email);
        if (user is null)
        {
            SpendHashingTime(password);
            return AuthErrors.InvalidCredentials;
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            // Same answer even if the password is right; a "locked" message would confirm the email.
            SpendHashingTime(password);
            _logger.LogWarning("Login attempt for locked user {UserId}", user.Id);
            return AuthErrors.InvalidCredentials;
        }

        if (!await _userManager.CheckPasswordAsync(user, password))
        {
            await _userManager.AccessFailedAsync(user);
            if (await _userManager.IsLockedOutAsync(user))
            {
                _logger.LogWarning("User {UserId} locked out until {LockoutEnd}", user.Id, user.LockoutEnd);
            }

            return AuthErrors.InvalidCredentials;
        }

        if (user.AccessFailedCount > 0)
        {
            await _userManager.ResetAccessFailedCountAsync(user);
        }

        return await ToAccountAsync(user);
    }

    public async Task<UserAccount?> FindAsync(Guid userId) =>
        await _userManager.FindByIdAsync(userId.ToString()) is { } user ? await ToAccountAsync(user) : null;

    // Verifying a password takes noticeable time. Without this, a fast answer would reveal that
    // the email does not exist (or is locked), even though the error is the same.
    private void SpendHashingTime(string password) =>
        _userManager.PasswordHasher.VerifyHashedPassword(null!, _dummyHash, password);

    private async Task<UserAccount> ToAccountAsync(ApplicationUser user) => new(
        user.Id,
        user.Email!,
        user.FirstName,
        user.LastName,
        user.CreatedAtUtc,
        [.. await _userManager.GetRolesAsync(user)]);

    private static Error ToError(IdentityResult result)
    {
        if (result.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail)
                or nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            return AuthErrors.EmailTaken;
        }

        // The validator catches these first; this covers rules that only Identity knows.
        return new ValidationError(result.Errors
            .GroupBy(e => e.Code.StartsWith("Password", StringComparison.Ordinal) ? "Password" : "Email", e => e.Description)
            .ToDictionary(group => group.Key, group => group.ToArray()));
    }
}
