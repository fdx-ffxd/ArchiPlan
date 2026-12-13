using ArchBudget.Application.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Auth;

public sealed class AuthService(
    IAuthRepository repository,
    IPasswordHasher passwordHasher,
    ITokenService tokenService)
{
    public async Task<OperationResult<AuthTokenResponse>> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return OperationResult.Failure<AuthTokenResponse>(
                OperationErrorKind.Validation,
                "Debe ingresar correo electrónico y contraseña.");
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var nowUtc = DateTimeOffset.UtcNow;
        var user = await repository.FindUserByEmailAsync(normalizedEmail, cancellationToken).ConfigureAwait(false);

        if (user is null || !passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            await repository.AddAuditLogAsync(
                AuditLog.Create(
                    user?.TenantId,
                    user?.Id,
                    normalizedEmail,
                    "AUTH_LOGIN_FAILED",
                    nameof(User),
                    user?.Id.ToString(),
                    "Credenciales inválidas.",
                    nowUtc),
                cancellationToken).ConfigureAwait(false);
            await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return OperationResult.Failure<AuthTokenResponse>(
                OperationErrorKind.Unauthorized,
                "Credenciales inválidas.");
        }

        if (!user.IsActive)
        {
            return OperationResult.Failure<AuthTokenResponse>(
                OperationErrorKind.Unauthorized,
                "La cuenta de usuario se encuentra suspendida.");
        }

        if (user.Role == UserRole.Professional && (user.Tenant is null || !user.Tenant.IsActive))
        {
            return OperationResult.Failure<AuthTokenResponse>(
                OperationErrorKind.Unauthorized,
                "El estudio asociado se encuentra inactivo.");
        }

        var response = await IssueSessionTokensAsync(user, nowUtc, "AUTH_LOGIN_SUCCESS", cancellationToken)
            .ConfigureAwait(false);

        return OperationResult.Success(response);
    }

    public async Task<OperationResult<AuthTokenResponse>> RefreshAsync(
        RefreshRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return OperationResult.Failure<AuthTokenResponse>(
                OperationErrorKind.Unauthorized,
                "El token de actualización es obligatorio.");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var tokenHash = tokenService.HashRefreshToken(request.RefreshToken.Trim());
        var existingToken = await repository.FindRefreshTokenByHashAsync(tokenHash, cancellationToken)
            .ConfigureAwait(false);

        if (existingToken is null || !existingToken.IsActive(nowUtc) || existingToken.User is null)
        {
            return OperationResult.Failure<AuthTokenResponse>(
                OperationErrorKind.Unauthorized,
                "La sesión expiró o el token de actualización no es válido.");
        }

        var user = existingToken.User;
        if (!user.IsActive || (user.Role == UserRole.Professional && (user.Tenant is null || !user.Tenant.IsActive)))
        {
            existingToken.Revoke(nowUtc);
            await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return OperationResult.Failure<AuthTokenResponse>(
                OperationErrorKind.Unauthorized,
                "La cuenta o el estudio ya no se encuentran activos.");
        }

        var accessPayload = tokenService.GenerateAccessToken(user, nowUtc);
        var refreshPayload = tokenService.GenerateRefreshToken();
        var refreshExpiresAtUtc = tokenService.ComputeRefreshTokenExpiration(nowUtc);

        existingToken.Revoke(nowUtc, refreshPayload.TokenHash);

        var replacementToken = RefreshToken.Create(
            user.Id,
            user.TenantId,
            refreshPayload.TokenHash,
            nowUtc,
            refreshExpiresAtUtc);

        await repository.AddRefreshTokenAsync(replacementToken, cancellationToken).ConfigureAwait(false);
        await repository.AddAuditLogAsync(
            AuditLog.Create(
                user.TenantId,
                user.Id,
                user.Email,
                "AUTH_REFRESH",
                nameof(RefreshToken),
                replacementToken.Id.ToString(),
                "Renovación silenciosa de sesión.",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(
            new AuthTokenResponse(
                accessPayload.Token,
                accessPayload.ExpiresAtUtc,
                refreshPayload.RawToken,
                refreshExpiresAtUtc,
                MapUser(user)));
    }

    public async Task<OperationResult<bool>> LogoutAsync(
        LogoutRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return OperationResult.Success(true);
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var tokenHash = tokenService.HashRefreshToken(request.RefreshToken.Trim());
        var existingToken = await repository.FindRefreshTokenByHashAsync(tokenHash, cancellationToken)
            .ConfigureAwait(false);

        if (existingToken is not null && existingToken.IsActive(nowUtc))
        {
            existingToken.Revoke(nowUtc);
            await repository.AddAuditLogAsync(
                AuditLog.Create(
                    existingToken.TenantId,
                    existingToken.UserId,
                    existingToken.User?.Email,
                    "AUTH_LOGOUT",
                    nameof(RefreshToken),
                    existingToken.Id.ToString(),
                    "Cierre de sesión explícito.",
                    nowUtc),
                cancellationToken).ConfigureAwait(false);
            await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return OperationResult.Success(true);
    }

    public async Task<OperationResult<AuthUserDto>> GetCurrentUserAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var user = await repository.FindUserByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (user is null || !user.IsActive)
        {
            return OperationResult.Failure<AuthUserDto>(
                OperationErrorKind.Unauthorized,
                "Usuario autenticado no encontrado o inactivo.");
        }

        return OperationResult.Success(MapUser(user));
    }

    private async Task<AuthTokenResponse> IssueSessionTokensAsync(
        User user,
        DateTimeOffset nowUtc,
        string auditAction,
        CancellationToken cancellationToken)
    {
        var accessPayload = tokenService.GenerateAccessToken(user, nowUtc);
        var refreshPayload = tokenService.GenerateRefreshToken();
        var refreshExpiresAtUtc = tokenService.ComputeRefreshTokenExpiration(nowUtc);

        var refreshToken = RefreshToken.Create(
            user.Id,
            user.TenantId,
            refreshPayload.TokenHash,
            nowUtc,
            refreshExpiresAtUtc);

        await repository.AddRefreshTokenAsync(refreshToken, cancellationToken).ConfigureAwait(false);
        await repository.AddAuditLogAsync(
            AuditLog.Create(
                user.TenantId,
                user.Id,
                user.Email,
                auditAction,
                nameof(User),
                user.Id.ToString(),
                "Inicio de sesión exitoso.",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new AuthTokenResponse(
            accessPayload.Token,
            accessPayload.ExpiresAtUtc,
            refreshPayload.RawToken,
            refreshExpiresAtUtc,
            MapUser(user));
    }

    private static AuthUserDto MapUser(User user) =>
        new(
            user.Id,
            user.Email,
            user.FullName,
            user.Role.ToString(),
            user.TenantId,
            user.Tenant?.Code,
            user.Tenant?.Name);
}
