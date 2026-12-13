using ArchBudget.Application.Auth;
using ArchBudget.Application.Common;
using ArchBudget.WebApi.Security;

namespace ArchBudget.WebApi.Endpoints;

internal static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/auth");

        group.MapPost("/login", async (
            LoginRequest request,
            AuthService authService,
            CancellationToken cancellationToken) =>
        {
            var result = await authService.LoginAsync(request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        }).AllowAnonymous().RequireRateLimiting(SecurityHardeningExtensions.AuthLoginRateLimitPolicy);

        group.MapPost("/refresh", async (
            RefreshRequest request,
            AuthService authService,
            CancellationToken cancellationToken) =>
        {
            var result = await authService.RefreshAsync(request, cancellationToken).ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        }).AllowAnonymous().RequireRateLimiting(SecurityHardeningExtensions.AuthSessionRateLimitPolicy);

        group.MapPost("/logout", async (
            LogoutRequest request,
            AuthService authService,
            CancellationToken cancellationToken) =>
        {
            await authService.LogoutAsync(request, cancellationToken).ConfigureAwait(false);
            return Results.NoContent();
        }).AllowAnonymous().RequireRateLimiting(SecurityHardeningExtensions.AuthSessionRateLimitPolicy);

        group.MapGet("/me", async (
            ITenantContext tenantContext,
            AuthService authService,
            CancellationToken cancellationToken) =>
        {
            if (!tenantContext.UserId.HasValue)
            {
                return Results.Unauthorized();
            }

            var result = await authService.GetCurrentUserAsync(tenantContext.UserId.Value, cancellationToken)
                .ConfigureAwait(false);
            return ResultMapper.ToHttpResult(result);
        }).RequireAuthorization();
    }
}
