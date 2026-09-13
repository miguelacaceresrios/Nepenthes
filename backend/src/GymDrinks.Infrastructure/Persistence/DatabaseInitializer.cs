using GymDrinks.Infrastructure.Persistence.Seed;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GymDrinks.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    private const int MaxConnectionAttempts = 12;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Aplica las migraciones pendientes y ejecuta el seed. Reintenta la conexión mientras SQL Server termina de arrancar.
    /// </summary>
    public static async Task MigrateAndSeedAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await db.Database.MigrateAsync(cancellationToken);
                break;
            }
            catch (SqlException exception) when (attempt < MaxConnectionAttempts)
            {
                logger.LogWarning(
                    "Base de datos no disponible (intento {Attempt}/{MaxAttempts}): {Message}",
                    attempt,
                    MaxConnectionAttempts,
                    exception.Message);
                await Task.Delay(RetryDelay, cancellationToken);
            }
        }

        logger.LogInformation("Migraciones aplicadas.");
        await scope.ServiceProvider.GetRequiredService<DataSeeder>().SeedAsync(cancellationToken);
        logger.LogInformation("Seed completado.");
    }
}
