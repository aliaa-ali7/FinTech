using FinTech.Identity.Domain;

namespace FinTech.Identity.Application.Abstractions;

public interface IRefreshTokenStore
{
    Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken);

    void Add(RefreshToken refreshToken);

    /// <summary>False if another request used one of the changed tokens in the meantime.</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Revokes every active token of the family, immediately.</summary>
    Task RevokeFamilyAsync(Guid familyId, DateTime nowUtc, CancellationToken cancellationToken);
}
