namespace ArchBudget.Application.Health;

public sealed class HealthCheckService(IDatabaseHealthChecker databaseHealthChecker)
{
    public async Task<HealthStatusResult> CheckAsync(CancellationToken cancellationToken)
    {
        var canConnect = await databaseHealthChecker.CanConnectAsync(cancellationToken).ConfigureAwait(false);

        return new HealthStatusResult(
            Status: canConnect ? "healthy" : "unhealthy",
            Database: canConnect ? "connected" : "disconnected",
            TimestampUtc: DateTimeOffset.UtcNow);
    }
}
