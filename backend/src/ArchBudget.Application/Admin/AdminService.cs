using ArchBudget.Application.Auth;
using ArchBudget.Application.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Admin;

public sealed class AdminService(
    IAdminRepository repository,
    IPasswordHasher passwordHasher,
    ITenantContext tenantContext)
{
    private const int MinimumPasswordLength = 8;

    public async Task<OperationResult<IReadOnlyList<TenantDto>>> GetTenantsAsync(CancellationToken cancellationToken)
    {
        if (!tenantContext.IsPlatformAdmin)
        {
            return Forbidden<IReadOnlyList<TenantDto>>();
        }

        var tenants = await repository.GetTenantsAsync(cancellationToken).ConfigureAwait(false);
        return OperationResult.Success<IReadOnlyList<TenantDto>>(tenants.Select(MapTenant).ToList());
    }

    public async Task<OperationResult<TenantDto>> CreateTenantAsync(
        CreateTenantRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!tenantContext.IsPlatformAdmin)
        {
            return Forbidden<TenantDto>();
        }

        Tenant tenant;
        var nowUtc = DateTimeOffset.UtcNow;
        try
        {
            tenant = Tenant.Create(request.Code, request.Name, request.TaxId, nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<TenantDto>(OperationErrorKind.Validation, ex.Message);
        }

        if (await repository.TenantCodeExistsAsync(tenant.Code, cancellationToken).ConfigureAwait(false))
        {
            return OperationResult.Failure<TenantDto>(
                OperationErrorKind.Conflict,
                $"Ya existe un estudio registrado con el código '{tenant.Code}'.");
        }

        await repository.AddTenantAsync(tenant, cancellationToken).ConfigureAwait(false);
        await repository.AddAuditLogAsync(
            AuditLog.Create(
                tenant.Id,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "TENANT_CREATED",
                nameof(Tenant),
                tenant.Id.ToString(),
                $"Alta de estudio {tenant.Code} - {tenant.Name}.",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapTenant(tenant));
    }

    public async Task<OperationResult<TenantDto>> UpdateTenantAsync(
        Guid tenantId,
        UpdateTenantRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!tenantContext.IsPlatformAdmin)
        {
            return Forbidden<TenantDto>();
        }

        var tenant = await repository.GetTenantByIdAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null)
        {
            return OperationResult.Failure<TenantDto>(OperationErrorKind.NotFound, "Estudio no encontrado.");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        try
        {
            tenant.UpdateDetails(request.Name, request.TaxId, request.IsActive, nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<TenantDto>(OperationErrorKind.Validation, ex.Message);
        }

        await repository.AddAuditLogAsync(
            AuditLog.Create(
                tenant.Id,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "TENANT_UPDATED",
                nameof(Tenant),
                tenant.Id.ToString(),
                $"Actualización de estudio {tenant.Code} (Activo: {tenant.IsActive}).",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapTenant(tenant));
    }

    public async Task<OperationResult<TenantDto>> SetTenantStatusAsync(
        Guid tenantId,
        SetActiveStatusRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!tenantContext.IsPlatformAdmin)
        {
            return Forbidden<TenantDto>();
        }

        var tenant = await repository.GetTenantByIdAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null)
        {
            return OperationResult.Failure<TenantDto>(OperationErrorKind.NotFound, "Estudio no encontrado.");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        tenant.SetActive(request.IsActive, nowUtc);

        await repository.AddAuditLogAsync(
            AuditLog.Create(
                tenant.Id,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "TENANT_STATUS_CHANGED",
                nameof(Tenant),
                tenant.Id.ToString(),
                $"Estado del estudio {tenant.Code} cambiado a {(request.IsActive ? "Activo" : "Suspendido")}.",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapTenant(tenant));
    }

    public async Task<OperationResult<IReadOnlyList<AdminUserDto>>> GetUsersAsync(CancellationToken cancellationToken)
    {
        if (!tenantContext.IsPlatformAdmin)
        {
            return Forbidden<IReadOnlyList<AdminUserDto>>();
        }

        var users = await repository.GetUsersAsync(cancellationToken).ConfigureAwait(false);
        return OperationResult.Success<IReadOnlyList<AdminUserDto>>(users.Select(MapAdminUser).ToList());
    }

    public async Task<OperationResult<AdminUserDto>> CreateUserAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!tenantContext.IsPlatformAdmin)
        {
            return Forbidden<AdminUserDto>();
        }

        if (!TryParseRole(request.Role, out var parsedRole))
        {
            return OperationResult.Failure<AdminUserDto>(
                OperationErrorKind.Validation,
                "El rol especificado debe ser 'Admin' o 'Professional'.");
        }

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < MinimumPasswordLength)
        {
            return OperationResult.Failure<AdminUserDto>(
                OperationErrorKind.Validation,
                $"La contraseña debe tener al menos {MinimumPasswordLength} caracteres.");
        }

        var resolvedTenantId = parsedRole == UserRole.Admin ? null : request.TenantId;
        Tenant? assignedTenant = null;
        if (resolvedTenantId.HasValue)
        {
            assignedTenant = await repository.GetTenantByIdAsync(resolvedTenantId.Value, cancellationToken)
                .ConfigureAwait(false);
            if (assignedTenant is null)
            {
                return OperationResult.Failure<AdminUserDto>(
                    OperationErrorKind.Validation,
                    "El estudio seleccionado no existe.");
            }
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var passwordHash = passwordHasher.Hash(request.Password);
        User user;
        try
        {
            user = User.Create(request.Email, request.FullName, passwordHash, parsedRole, resolvedTenantId, nowUtc);
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<AdminUserDto>(OperationErrorKind.Validation, ex.Message);
        }

        if (await repository.UserEmailExistsAsync(user.Email, cancellationToken).ConfigureAwait(false))
        {
            return OperationResult.Failure<AdminUserDto>(
                OperationErrorKind.Conflict,
                $"Ya existe un usuario registrado con el correo '{user.Email}'.");
        }

        await repository.AddUserAsync(user, cancellationToken).ConfigureAwait(false);
        await repository.AddAuditLogAsync(
            AuditLog.Create(
                user.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "USER_CREATED",
                nameof(User),
                user.Id.ToString(),
                $"Alta de usuario {user.Email} con rol {user.Role}.",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(
            new AdminUserDto(
                user.Id,
                user.Email,
                user.FullName,
                user.Role.ToString(),
                user.TenantId,
                assignedTenant?.Code,
                assignedTenant?.Name,
                user.IsActive,
                user.CreatedAtUtc,
                user.UpdatedAtUtc));
    }

    public async Task<OperationResult<AdminUserDto>> UpdateUserAsync(
        Guid userId,
        UpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!tenantContext.IsPlatformAdmin)
        {
            return Forbidden<AdminUserDto>();
        }

        var user = await repository.GetUserByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return OperationResult.Failure<AdminUserDto>(OperationErrorKind.NotFound, "Usuario no encontrado.");
        }

        if (!TryParseRole(request.Role, out var parsedRole))
        {
            return OperationResult.Failure<AdminUserDto>(
                OperationErrorKind.Validation,
                "El rol especificado debe ser 'Admin' o 'Professional'.");
        }

        if (tenantContext.UserId == user.Id && (!request.IsActive || parsedRole != UserRole.Admin))
        {
            return OperationResult.Failure<AdminUserDto>(
                OperationErrorKind.Validation,
                "No puede suspender ni quitar el rol de administrador a su propia cuenta.");
        }

        var resolvedTenantId = parsedRole == UserRole.Admin ? null : request.TenantId;
        Tenant? assignedTenant = null;
        if (resolvedTenantId.HasValue)
        {
            assignedTenant = await repository.GetTenantByIdAsync(resolvedTenantId.Value, cancellationToken)
                .ConfigureAwait(false);
            if (assignedTenant is null)
            {
                return OperationResult.Failure<AdminUserDto>(
                    OperationErrorKind.Validation,
                    "El estudio seleccionado no existe.");
            }
        }

        var nowUtc = DateTimeOffset.UtcNow;
        try
        {
            user.UpdateProfile(request.FullName, parsedRole, resolvedTenantId, request.IsActive, nowUtc);
            if (!string.IsNullOrWhiteSpace(request.NewPassword))
            {
                if (request.NewPassword.Length < MinimumPasswordLength)
                {
                    return OperationResult.Failure<AdminUserDto>(
                        OperationErrorKind.Validation,
                        $"La nueva contraseña debe tener al menos {MinimumPasswordLength} caracteres.");
                }

                user.ChangePasswordHash(passwordHasher.Hash(request.NewPassword), nowUtc);
            }
        }
        catch (ArgumentException ex)
        {
            return OperationResult.Failure<AdminUserDto>(OperationErrorKind.Validation, ex.Message);
        }

        if (!request.IsActive)
        {
            await repository.RevokeActiveRefreshTokensForUserAsync(user.Id, nowUtc, cancellationToken)
                .ConfigureAwait(false);
        }

        await repository.AddAuditLogAsync(
            AuditLog.Create(
                user.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "USER_UPDATED",
                nameof(User),
                user.Id.ToString(),
                $"Actualización de usuario {user.Email} (Rol: {user.Role}, Activo: {user.IsActive}).",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(
            new AdminUserDto(
                user.Id,
                user.Email,
                user.FullName,
                user.Role.ToString(),
                user.TenantId,
                assignedTenant?.Code ?? user.Tenant?.Code,
                assignedTenant?.Name ?? user.Tenant?.Name,
                user.IsActive,
                user.CreatedAtUtc,
                user.UpdatedAtUtc));
    }

    public async Task<OperationResult<AdminUserDto>> SetUserStatusAsync(
        Guid userId,
        SetActiveStatusRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!tenantContext.IsPlatformAdmin)
        {
            return Forbidden<AdminUserDto>();
        }

        var user = await repository.GetUserByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return OperationResult.Failure<AdminUserDto>(OperationErrorKind.NotFound, "Usuario no encontrado.");
        }

        if (tenantContext.UserId == user.Id && !request.IsActive)
        {
            return OperationResult.Failure<AdminUserDto>(
                OperationErrorKind.Validation,
                "No puede suspender su propia cuenta de administrador.");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        user.SetActive(request.IsActive, nowUtc);
        if (!request.IsActive)
        {
            await repository.RevokeActiveRefreshTokensForUserAsync(user.Id, nowUtc, cancellationToken)
                .ConfigureAwait(false);
        }

        await repository.AddAuditLogAsync(
            AuditLog.Create(
                user.TenantId,
                tenantContext.UserId,
                tenantContext.UserEmail,
                "USER_STATUS_CHANGED",
                nameof(User),
                user.Id.ToString(),
                $"Estado del usuario {user.Email} cambiado a {(request.IsActive ? "Activo" : "Suspendido")}.",
                nowUtc),
            cancellationToken).ConfigureAwait(false);
        await repository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return OperationResult.Success(MapAdminUser(user));
    }

    public async Task<OperationResult<IReadOnlyList<AuditLogDto>>> GetAuditLogsAsync(
        AuditLogFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);

        if (!tenantContext.IsPlatformAdmin)
        {
            return Forbidden<IReadOnlyList<AuditLogDto>>();
        }

        var sanitizedLimit = Math.Clamp(filter.Limit <= 0 ? 100 : filter.Limit, 1, 500);
        var normalizedFilter = filter with { Limit = sanitizedLimit };
        var logs = await repository.GetAuditLogsAsync(normalizedFilter, cancellationToken).ConfigureAwait(false);

        var items = logs.Select(log => new AuditLogDto(
            log.Id,
            log.TenantId,
            log.UserId,
            log.UserEmail,
            log.Action,
            log.EntityType,
            log.EntityId,
            log.Details,
            log.OccurredAtUtc)).ToList();

        return OperationResult.Success<IReadOnlyList<AuditLogDto>>(items);
    }

    private static OperationResult<T> Forbidden<T>() =>
        OperationResult.Failure<T>(
            OperationErrorKind.Forbidden,
            "Se requiere rol de Administrador para ejecutar esta operación.");

    private static bool TryParseRole(string rawRole, out UserRole role)
    {
        if (Enum.TryParse<UserRole>(rawRole?.Trim(), ignoreCase: true, out var parsed)
            && Enum.IsDefined(parsed))
        {
            role = parsed;
            return true;
        }

        role = default;
        return false;
    }

    private static TenantDto MapTenant(Tenant tenant) =>
        new(
            tenant.Id,
            tenant.Code,
            tenant.Name,
            tenant.TaxId,
            tenant.IsActive,
            tenant.CreatedAtUtc,
            tenant.UpdatedAtUtc);

    private static AdminUserDto MapAdminUser(User user) =>
        new(
            user.Id,
            user.Email,
            user.FullName,
            user.Role.ToString(),
            user.TenantId,
            user.Tenant?.Code,
            user.Tenant?.Name,
            user.IsActive,
            user.CreatedAtUtc,
            user.UpdatedAtUtc);
}
