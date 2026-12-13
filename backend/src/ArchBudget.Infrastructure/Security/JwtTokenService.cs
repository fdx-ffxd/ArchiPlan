using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using ArchBudget.Application.Auth;
using ArchBudget.Domain.Entities;
using Microsoft.IdentityModel.Tokens;

namespace ArchBudget.Infrastructure.Security;

public sealed class JwtTokenService : ITokenService
{
    public const string TenantIdClaimType = "tenant_id";
    public const string RoleClaimType = "role";

    private readonly JwtOptions _options;
    private readonly SymmetricSecurityKey _signingKey;
    private readonly JwtSecurityTokenHandler _tokenHandler = new();

    public JwtTokenService(JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.SigningKey) || Encoding.UTF8.GetByteCount(options.SigningKey) < 32)
        {
            throw new InvalidOperationException(
                "La clave de firma JWT ('Jwt:SigningKey') debe tener al menos 32 bytes.");
        }

        _options = options;
        _signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey));
    }

    public AccessTokenPayload GenerateAccessToken(User user, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(user);

        var expiresAtUtc = nowUtc.AddMinutes(_options.AccessTokenMinutes > 0 ? _options.AccessTokenMinutes : 15);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(JwtRegisteredClaimNames.Name, user.FullName),
            new(RoleClaimType, user.Role.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        if (user.TenantId.HasValue)
        {
            claims.Add(new Claim(TenantIdClaimType, user.TenantId.Value.ToString()));
        }

        var credentials = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256);
        var descriptor = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: nowUtc.UtcDateTime,
            expires: expiresAtUtc.UtcDateTime,
            signingCredentials: credentials);

        var serializedToken = _tokenHandler.WriteToken(descriptor);
        return new AccessTokenPayload(serializedToken, expiresAtUtc);
    }

    public RefreshTokenPayload GenerateRefreshToken()
    {
        var rawBytes = RandomNumberGenerator.GetBytes(64);
        var rawToken = Base64UrlEncoder.Encode(rawBytes);
        var tokenHash = HashRefreshToken(rawToken);
        return new RefreshTokenPayload(rawToken, tokenHash);
    }

    public string HashRefreshToken(string rawToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            throw new ArgumentException("El token de actualización no puede estar vacío.", nameof(rawToken));
        }

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hashBytes);
    }

    public DateTimeOffset ComputeRefreshTokenExpiration(DateTimeOffset nowUtc)
    {
        var days = _options.RefreshTokenDays > 0 ? _options.RefreshTokenDays : 7;
        return nowUtc.AddDays(days);
    }

    public ClaimsPrincipal? ValidateAccessToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var validationParameters = CreateTokenValidationParameters(_options);
        try
        {
            var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
            return handler.ValidateToken(token, validationParameters, out _);
        }
        catch (SecurityTokenException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    public static TokenValidationParameters CreateTokenValidationParameters(JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey));

        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = options.Issuer,
            ValidateAudience = true,
            ValidAudience = options.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = key,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = JwtRegisteredClaimNames.Sub,
            RoleClaimType = RoleClaimType
        };
    }
}
