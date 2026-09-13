namespace GymDrinks.Infrastructure.Persistence.Seed;

public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public string AdminUsername { get; set; } = "admin";
    public string AdminFullName { get; set; } = "Administrador";

    /// <summary>Obligatoria solo la primera vez, cuando todavía no existe ningún usuario.</summary>
    public string? AdminPassword { get; set; }

    public string BusinessName { get; set; } = "Mi Gimnasio";
    public string CurrencyCode { get; set; } = "COP";
    public string TimeZoneId { get; set; } = "America/Bogota";

    /// <summary>Crea categorías, marcas, productos y proveedores de ejemplo si no hay productos.</summary>
    public bool SampleCatalog { get; set; } = true;

    /// <summary>
    /// Genera 30 días de compras y ventas ficticias y un usuario cajero de prueba. Solo para demos: desactivar en producción.
    /// </summary>
    public bool DemoActivity { get; set; }

    public string DemoCashierUsername { get; set; } = "cajero";
    public string? DemoCashierPassword { get; set; }
}
