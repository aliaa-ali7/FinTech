using FinTech.BuildingBlocks.Results;

namespace FinTech.Identity.Application.Auth;

public static class AuthErrors
{
    // One error for unknown email, wrong password and locked account: never say which one it was.
    public static readonly Error InvalidCredentials =
        Error.Unauthorized("Auth.InvalidCredentials", "Email or password is incorrect.");

    // One error for unknown, expired and reused tokens, for the same reason.
    public static readonly Error InvalidRefreshToken =
        Error.Unauthorized("Auth.InvalidRefreshToken", "The refresh token is invalid. Please log in again.");

    public static readonly Error EmailTaken =
        Error.Conflict("Auth.EmailTaken", "An account with this email already exists.");

    public static readonly Error UserNotFound =
        Error.NotFound("Auth.UserNotFound", "The user no longer exists.");
}
