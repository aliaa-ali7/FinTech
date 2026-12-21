using FluentValidation;

namespace FinTech.Identity.Application.Auth;

/// <summary>
/// The password rules. ASP.NET Core Identity is configured with the same minimum length and
/// enforces the same character classes as a second line of defence.
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;

    // Hashing is slow on purpose, so do not accept unlimited input.
    public const int MaxLength = 128;

    internal static IRuleBuilderOptions<T, string> FollowsPasswordPolicy<T>(this IRuleBuilder<T, string> rule) => rule
        .NotEmpty()
        .MinimumLength(MinLength)
        .MaximumLength(MaxLength)
        .Matches("[A-Z]").WithMessage("Password must contain an uppercase letter.")
        .Matches("[a-z]").WithMessage("Password must contain a lowercase letter.")
        .Matches("[0-9]").WithMessage("Password must contain a digit.")
        .Matches("[^a-zA-Z0-9]").WithMessage("Password must contain a symbol.");
}
