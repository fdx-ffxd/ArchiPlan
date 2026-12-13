using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Auth;

public sealed record AccessTokenPayload(string Token, DateTimeOffset ExpiresAtUtc);

public sealed record RefreshTokenPayload(string RawToken, string TokenHash);

public interface ITokenService
{
    AccessTokenPayload GenerateAccessToken(User user, DateTimeOffset nowUtc);
    RefreshTokenPayload GenerateRefreshToken();
    string HashRefreshToken(string rawToken);
    DateTimeOffset ComputeRefreshTokenExpiration(DateTimeOffset nowUtc);
}
