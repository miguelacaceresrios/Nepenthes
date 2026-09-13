using System.ComponentModel.DataAnnotations;

namespace GymDrinks.Application.Common.Options;

public sealed class SalesOptions
{
    public const string SectionName = "Sales";

    /// <summary>Minutos durante los que un cajero puede anular sus propias ventas.</summary>
    [Range(0, 1440)]
    public int CashierVoidWindowMinutes { get; set; } = 30;
}

public sealed class SecurityOptions
{
    public const string SectionName = "Security";

    [Range(1, 20)]
    public int MaxFailedLoginAttempts { get; set; } = 5;

    [Range(1, 1440)]
    public int LockoutMinutes { get; set; } = 15;

    [Range(1, 720)]
    public int RefreshTokenHours { get; set; } = 12;

    /// <summary>
    /// Margen en que un refresh token recién rotado puede volver a usarse (pestañas o peticiones simultáneas)
    /// sin considerarse robo.
    /// </summary>
    [Range(0, 300)]
    public int RefreshTokenReuseGraceSeconds { get; set; } = 30;
}
