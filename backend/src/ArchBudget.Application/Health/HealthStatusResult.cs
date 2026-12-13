namespace ArchBudget.Application.Health;

public sealed record HealthStatusResult(
    string Status,
    string Database,
    DateTimeOffset TimestampUtc);
