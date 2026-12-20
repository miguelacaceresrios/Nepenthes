using Nepenthes.Domain.Common;

namespace Nepenthes.Domain.Purchasing;

public sealed class Supplier : IHasTimestamps
{
    public const int NameMaxLength = 120;
    public const int TaxIdMaxLength = 20;
    public const int ContactNameMaxLength = 100;
    public const int PhoneMaxLength = 30;
    public const int EmailMaxLength = 120;
    public const int AddressMaxLength = 200;
    public const int NotesMaxLength = 500;

    private Supplier()
    {
    }

    public Supplier(SupplierDetails details)
    {
        Update(details);
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? TaxId { get; private set; }
    public string? ContactName { get; private set; }
    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    public string? Address { get; private set; }
    public string? Notes { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public void Update(SupplierDetails details)
    {
        Name = Guard.Required(details.Name, "nombre", NameMaxLength);
        TaxId = Guard.Optional(details.TaxId, "NIT / identificación", TaxIdMaxLength);
        ContactName = Guard.Optional(details.ContactName, "contacto", ContactNameMaxLength);
        Phone = Guard.Optional(details.Phone, "teléfono", PhoneMaxLength);
        Email = Guard.Optional(details.Email, "correo", EmailMaxLength)?.ToLowerInvariant();
        Address = Guard.Optional(details.Address, "dirección", AddressMaxLength);
        Notes = Guard.Optional(details.Notes, "notas", NotesMaxLength);
    }

    public void SetActive(bool isActive) => IsActive = isActive;
}

public sealed record SupplierDetails(
    string Name,
    string? TaxId,
    string? ContactName,
    string? Phone,
    string? Email,
    string? Address,
    string? Notes);
