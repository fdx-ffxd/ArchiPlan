using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed class ProjectWorkHoliday : ITenantScopedEntity
{
    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid ProjectId { get; private set; }
    public DateOnly HolidayDate { get; private set; }
    public string Description { get; private set; } = string.Empty;

    private ProjectWorkHoliday()
    {
    }

    public static ProjectWorkHoliday Create(
        Guid tenantId,
        Guid projectId,
        DateOnly holidayDate,
        string description)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("El estudio (Tenant) es obligatorio.", nameof(tenantId));
        }

        if (projectId == Guid.Empty)
        {
            throw new ArgumentException("El proyecto es obligatorio.", nameof(projectId));
        }

        if (holidayDate == default)
        {
            throw new ArgumentException("La fecha del día no laborable es obligatoria.", nameof(holidayDate));
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("La descripción del día no laborable es obligatoria.", nameof(description));
        }

        var trimmed = description.Trim();
        if (trimmed.Length > 200)
        {
            throw new ArgumentException("La descripción del feriado no puede superar los 200 caracteres.", nameof(description));
        }

        return new ProjectWorkHoliday
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = projectId,
            HolidayDate = holidayDate,
            Description = trimmed
        };
    }
}
