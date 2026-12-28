// Infrastructure/Database/DatabaseHealthCheck.cs
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ApiRespaldoDocumental.Infrastructure.Database;

public sealed class DatabaseHealthCheck(BlogDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await db.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy("Base de datos OK")
                : HealthCheckResult.Unhealthy("La base de datos no respondió correctamente");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("No se pudo conectar a la base de datos", ex);
        }
    }
}