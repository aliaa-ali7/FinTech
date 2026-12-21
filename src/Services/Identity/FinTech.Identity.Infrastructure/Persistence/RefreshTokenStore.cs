using FinTech.Identity.Application.Abstractions;
using FinTech.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace FinTech.Identity.Infrastructure.Persistence;

internal sealed class RefreshTokenStore : IRefreshTokenStore
{
    private readonly AppIdentityDbContext _dbContext;

    public RefreshTokenStore(AppIdentityDbContext dbContext) => _dbContext = dbContext;

    public Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        _dbContext.RefreshTokens.SingleOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);

    public void Add(RefreshToken refreshToken) => _dbContext.RefreshTokens.Add(refreshToken);

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    public Task RevokeFamilyAsync(Guid familyId, DateTime nowUtc, CancellationToken cancellationToken) =>
        _dbContext.RefreshTokens
            .Where(token => token.FamilyId == familyId && token.RevokedAtUtc == null)
            .ExecuteUpdateAsync(set => set.SetProperty(token => token.RevokedAtUtc, nowUtc), cancellationToken);
}
