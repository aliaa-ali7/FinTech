using FinTech.BuildingBlocks.Domain;

namespace FinTech.Identity.Domain;

/// <summary>
/// A single-use refresh token. Every refresh replaces it with a new one of the same family;
/// a family is one login session.
/// </summary>
public sealed class RefreshToken : Entity<Guid>
{
    private RefreshToken(Guid userId, Guid familyId, string tokenHash, DateTime nowUtc, TimeSpan lifetime)
        : base(Guid.CreateVersion7())
    {
        UserId = userId;
        FamilyId = familyId;
        TokenHash = tokenHash;
        CreatedAtUtc = nowUtc;
        ExpiresAtUtc = nowUtc + lifetime;
    }

    // For EF Core.
    private RefreshToken()
    {
        TokenHash = string.Empty;
    }

    public Guid UserId { get; private init; }

    public Guid FamilyId { get; private init; }

    /// <summary>SHA-256 of the token. The token itself is never stored.</summary>
    public string TokenHash { get; private init; }

    public DateTime CreatedAtUtc { get; private init; }

    public DateTime ExpiresAtUtc { get; private init; }

    public DateTime? RevokedAtUtc { get; private set; }

    public bool IsRevoked => RevokedAtUtc is not null;

    public bool IsExpired(DateTime nowUtc) => nowUtc >= ExpiresAtUtc;

    /// <summary>First token of a new session.</summary>
    public static RefreshToken StartFamily(Guid userId, string tokenHash, DateTime nowUtc, TimeSpan lifetime) =>
        new(userId, Guid.CreateVersion7(), tokenHash, nowUtc, lifetime);

    /// <summary>Uses this token up and returns its successor.</summary>
    public RefreshToken Rotate(string newTokenHash, DateTime nowUtc, TimeSpan lifetime)
    {
        if (IsRevoked || IsExpired(nowUtc))
        {
            throw new InvalidOperationException("Only an active refresh token can be rotated.");
        }

        RevokedAtUtc = nowUtc;
        return new RefreshToken(UserId, FamilyId, newTokenHash, nowUtc, lifetime);
    }
}
