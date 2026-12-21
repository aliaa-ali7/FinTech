using Microsoft.AspNetCore.Identity;

namespace FinTech.Identity.Infrastructure.Users;

/// <summary>
/// The Identity user row. It stays in Infrastructure because its base class is a framework type;
/// the Application layer works with <c>UserAccount</c>.
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser() => Id = Guid.CreateVersion7();

    public required string FirstName { get; set; }

    public required string LastName { get; set; }

    public DateTime CreatedAtUtc { get; init; }
}
