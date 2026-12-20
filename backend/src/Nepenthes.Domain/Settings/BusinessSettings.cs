using Nepenthes.Domain.Common;

namespace Nepenthes.Domain.Settings;

/// <summary>
/// Datos del negocio (encabezado del ticket, moneda y zona horaria de los reportes). Existe una sola fila.
/// </summary>
public sealed class BusinessSettings
{
    public const int SingletonId = 1;
    public const int BusinessNameMaxLength = 120;
    public const int TaxIdMaxLength = 30;
    public const int AddressMaxLength = 200;
    public const int PhoneMaxLength = 30;
    public const int TimeZoneIdMaxLength = 60;
    public const int TicketFooterMaxLength = 250;

    private BusinessSettings()
    {
    }

    public BusinessSettings(BusinessSettingsDetails details, DateTime updatedAt)
    {
        Id = SingletonId;
        Update(details, updatedAt);
    }

    public int Id { get; private set; }
    public string BusinessName { get; private set; } = string.Empty;
    public string? TaxId { get; private set; }
    public string? Address { get; private set; }
    public string? Phone { get; private set; }
    public string CurrencyCode { get; private set; } = string.Empty;
    public string TimeZoneId { get; private set; } = string.Empty;
    public string? TicketFooter { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public void Update(BusinessSettingsDetails details, DateTime updatedAt)
    {
        var currencyCode = Guard.Required(details.CurrencyCode, "moneda", 3).ToUpperInvariant();
        if (currencyCode.Length != 3 || !currencyCode.All(char.IsAsciiLetterUpper))
        {
            throw new DomainException("settings.invalid_currency", "La moneda debe ser un código ISO de 3 letras (ej. COP, USD).");
        }

        var timeZoneId = Guard.Required(details.TimeZoneId, "zona horaria", TimeZoneIdMaxLength);
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out _))
        {
            throw new DomainException("settings.invalid_time_zone", $"La zona horaria '{timeZoneId}' no existe.");
        }

        BusinessName = Guard.Required(details.BusinessName, "nombre del negocio", BusinessNameMaxLength);
        TaxId = Guard.Optional(details.TaxId, "NIT / identificación", TaxIdMaxLength);
        Address = Guard.Optional(details.Address, "dirección", AddressMaxLength);
        Phone = Guard.Optional(details.Phone, "teléfono", PhoneMaxLength);
        CurrencyCode = currencyCode;
        TimeZoneId = timeZoneId;
        TicketFooter = Guard.Optional(details.TicketFooter, "pie del ticket", TicketFooterMaxLength);
        UpdatedAt = updatedAt;
    }
}

public sealed record BusinessSettingsDetails(
    string BusinessName,
    string? TaxId,
    string? Address,
    string? Phone,
    string CurrencyCode,
    string TimeZoneId,
    string? TicketFooter);
