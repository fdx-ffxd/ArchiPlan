using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed class AuditLog : ITenantScopedEntity
{
    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid? UserId { get; private set; }
    public string? UserEmail { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string EntityType { get; private set; } = string.Empty;
    public string? EntityId { get; private set; }
    public string? Details { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }

    private AuditLog()
    {
    }

    public static AuditLog Create(
        Guid? tenantId,
        Guid? userId,
        string? userEmail,
        string action,
        string entityType,
        string? entityId,
        string? details,
        DateTimeOffset occurredAtUtc)
    {
        if (string.IsNullOrWhiteSpace(action))
        {
            throw new ArgumentException("La acción de auditoría es obligatoria.", nameof(action));
        }

        if (string.IsNullOrWhiteSpace(entityType))
        {
            throw new ArgumentException("El tipo de entidad auditada es obligatorio.", nameof(entityType));
        }

        return new AuditLog
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            UserId = userId,
            UserEmail = string.IsNullOrWhiteSpace(userEmail) ? null : userEmail.Trim().ToLowerInvariant(),
            Action = action.Trim().ToUpperInvariant(),
            EntityType = entityType.Trim(),
            EntityId = string.IsNullOrWhiteSpace(entityId) ? null : entityId.Trim(),
            Details = string.IsNullOrWhiteSpace(details) ? null : details.Trim(),
            OccurredAtUtc = occurredAtUtc
        };
    }
}
