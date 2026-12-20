using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Nepenthes.Infrastructure.Persistence;

/// <summary>
/// Usado por <c>dotnet ef</c> para generar migraciones sin arrancar la API.
/// Generar migraciones no requiere conexión; aplicarlas desde la CLI usa NEPENTHES_DESIGN_CONNECTION.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    private const string FallbackConnection =
        "Server=localhost,1433;Database=Nepenthes;User Id=sa;Password=change_me;TrustServerCertificate=True";

    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("NEPENTHES_DESIGN_CONNECTION") ?? FallbackConnection;
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connectionString).Options;

        return new AppDbContext(options, TimeProvider.System);
    }
}
