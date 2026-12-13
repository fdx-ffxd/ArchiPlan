namespace ArchBudget.Application.Admin;

public sealed record TenantDto(
    Guid Id,
    string Code,
    string Name,
    string? TaxId,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);

public sealed record CreateTenantRequest(
    string Code,
    string Name,
    string? TaxId);

public sealed record UpdateTenantRequest(
    string Name,
    string? TaxId,
    bool IsActive);

public sealed record SetActiveStatusRequest(bool IsActive);

public sealed record AdminUserDto(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    Guid? TenantId,
    string? TenantCode,
    string? TenantName,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);

public sealed record CreateUserRequest(
    string Email,
    string FullName,
    string Password,
    string Role,
    Guid? TenantId);

public sealed record UpdateUserRequest(
    string FullName,
    string Role,
    Guid? TenantId,
    bool IsActive,
    string? NewPassword);

public sealed record AuditLogFilter(
    DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc,
    Guid? UserId,
    string? UserEmail,
    int Limit = 100);

public sealed record AuditLogDto(
    Guid Id,
    Guid? TenantId,
    Guid? UserId,
    string? UserEmail,
    string Action,
    string EntityType,
    string? EntityId,
    string? Details,
    DateTimeOffset OccurredAtUtc);
