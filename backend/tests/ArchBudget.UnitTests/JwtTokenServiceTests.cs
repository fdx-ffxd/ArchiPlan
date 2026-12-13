using System.IdentityModel.Tokens.Jwt;
using ArchBudget.Domain.Entities;
using ArchBudget.Infrastructure.Security;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class JwtTokenServiceTests
{
    private static JwtOptions CreateOptions(int accessTokenMinutes = 15) => new()
    {
        Issuer = "ArchBudget.TestApi",
        Audience = "ArchBudget.TestWeb",
        SigningKey = "SUPER_SECRET_TEST_SIGNING_KEY_WITH_MORE_THAN_32_BYTES!",
        AccessTokenMinutes = accessTokenMinutes,
        RefreshTokenDays = 7
    };

    [Fact]
    public void GenerateAndValidateAccessToken_ForProfessional_IncludesRoleAndTenantClaims()
    {
        var service = new JwtTokenService(CreateOptions());
        var tenantId = Guid.NewGuid();
        var nowUtc = DateTimeOffset.UtcNow;
        var user = User.Create(
            "arq@estudio.com",
            "Arq. Juan Pérez",
            "hash-placeholder",
            UserRole.Professional,
            tenantId,
            nowUtc);

        var payload = service.GenerateAccessToken(user, nowUtc);
        var principal = service.ValidateAccessToken(payload.Token);

        principal.Should().NotBeNull();
        principal!.FindFirst(JwtRegisteredClaimNames.Sub)?.Value.Should().Be(user.Id.ToString());
        principal.FindFirst(JwtRegisteredClaimNames.Email)?.Value.Should().Be("arq@estudio.com");
        principal.FindFirst(JwtTokenService.RoleClaimType)?.Value.Should().Be("Professional");
        principal.FindFirst(JwtTokenService.TenantIdClaimType)?.Value.Should().Be(tenantId.ToString());
        principal.IsInRole("Professional").Should().BeTrue();
        principal.IsInRole("Admin").Should().BeFalse();
    }

    [Fact]
    public void ValidateAccessToken_WhenTokenIsTamperedOrExpired_ReturnsNull()
    {
        var service = new JwtTokenService(CreateOptions(accessTokenMinutes: 5));
        var nowUtc = DateTimeOffset.UtcNow;
        var admin = User.Create(
            "admin@archiplan.local",
            "Administrador",
            "hash-placeholder",
            UserRole.Admin,
            tenantId: null,
            nowUtc);

        var validPayload = service.GenerateAccessToken(admin, nowUtc);
        var tamperedToken = validPayload.Token + "tampered";
        var expiredPayload = service.GenerateAccessToken(admin, nowUtc.AddMinutes(-10));

        service.ValidateAccessToken(tamperedToken).Should().BeNull();
        service.ValidateAccessToken(expiredPayload.Token).Should().BeNull();
    }

    [Fact]
    public void Constructor_WhenSigningKeyIsTooShort_ThrowsInvalidOperationException()
    {
        var shortKeyOptions = new JwtOptions { SigningKey = "short-key" };

        var act = () => new JwtTokenService(shortKeyOptions);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void GenerateRefreshToken_ReturnsUniqueRawTokensAndDeterministicHash()
    {
        var service = new JwtTokenService(CreateOptions());

        var first = service.GenerateRefreshToken();
        var second = service.GenerateRefreshToken();

        first.RawToken.Should().NotBe(second.RawToken);
        first.TokenHash.Should().Be(service.HashRefreshToken(first.RawToken));
    }
}
