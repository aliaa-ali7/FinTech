using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using FinTech.Identity.Application.Abstractions;

namespace FinTech.Identity.Application.Auth;

public sealed record GetCurrentUserQuery(Guid UserId) : IQuery<UserAccount>;

internal sealed class GetCurrentUserQueryHandler : IQueryHandler<GetCurrentUserQuery, UserAccount>
{
    private readonly IUserAccounts _users;

    public GetCurrentUserQueryHandler(IUserAccounts users) => _users = users;

    public async Task<Result<UserAccount>> HandleAsync(
        GetCurrentUserQuery request, CancellationToken cancellationToken) =>
        await _users.FindAsync(request.UserId) is { } user ? user : AuthErrors.UserNotFound;
}
