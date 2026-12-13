using System.IdentityModel.Tokens.Jwt;
using ArchBudget.Application.Common;
using ArchBudget.Domain.Entities;
using ArchBudget.Infrastructure.Security;

namespace ArchBudget.WebApi.Security;

public sealed class HttpTenantContext(IHttpContextAccessor httpContextAccessor) : ITenantContext
{
    public Guid? TenantId
    {
        get
        {
            var raw = httpContextAccessor.HttpContext?.User.FindFirst(JwtTokenService.TenantIdClaimType)?.Value;
            return Guid.TryParse(raw, out var parsed) ? parsed : null;
        }
    }

    public Guid? UserId
    {
        get
        {
            var raw = httpContextAccessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            return Guid.TryParse(raw, out var parsed) ? parsed : null;
        }
    }

    public string? UserEmail =>
        httpContextAccessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Email)?.Value;

    public bool IsPlatformAdmin
    {
        get
        {
            var user = httpContextAccessor.HttpContext?.User;
            return user?.Identity?.IsAuthenticated == true
                && user.IsInRole(nameof(UserRole.Admin));
        }
    }
}
