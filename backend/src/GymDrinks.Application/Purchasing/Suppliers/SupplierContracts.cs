using FluentValidation;
using GymDrinks.Application.Common.Paging;
using GymDrinks.Domain.Purchasing;

namespace GymDrinks.Application.Purchasing.Suppliers;

public sealed record SupplierDto(
    int Id,
    string Name,
    string? TaxId,
    string? ContactName,
    string? Phone,
    string? Email,
    string? Address,
    string? Notes,
    bool IsActive,
    int PurchaseCount,
    DateOnly? LastPurchaseDate,
    DateTime CreatedAt);

public sealed record SupplierOptionDto(int Id, string Name);

public sealed record SupplierSearchQuery : PageQuery
{
    public string? Search { get; init; }
    public bool IncludeInactive { get; init; }
}

public sealed record SaveSupplierRequest(
    string Name,
    string? TaxId,
    string? ContactName,
    string? Phone,
    string? Email,
    string? Address,
    string? Notes);

public sealed class SupplierSearchQueryValidator : PageQueryValidator<SupplierSearchQuery>
{
    public SupplierSearchQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(Supplier.NameMaxLength).WithName("búsqueda");
    }
}

public sealed class SaveSupplierRequestValidator : AbstractValidator<SaveSupplierRequest>
{
    public SaveSupplierRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(Supplier.NameMaxLength).WithName("nombre");
        RuleFor(request => request.TaxId)
            .MaximumLength(Supplier.TaxIdMaxLength)
            .Matches("^[0-9A-Za-z.\\- ]*$").WithMessage("La identificación solo admite letras, números, puntos y guiones.")
            .WithName("NIT / identificación");
        RuleFor(request => request.ContactName).MaximumLength(Supplier.ContactNameMaxLength).WithName("contacto");
        RuleFor(request => request.Phone)
            .MaximumLength(Supplier.PhoneMaxLength)
            .Matches("^[0-9+()\\- ]*$").WithMessage("El teléfono solo admite números, espacios y los símbolos + ( ) -.")
            .WithName("teléfono");
        RuleFor(request => request.Email)
            .MaximumLength(Supplier.EmailMaxLength)
            .EmailAddress()
            .When(request => !string.IsNullOrWhiteSpace(request.Email))
            .WithName("correo");
        RuleFor(request => request.Address).MaximumLength(Supplier.AddressMaxLength).WithName("dirección");
        RuleFor(request => request.Notes).MaximumLength(Supplier.NotesMaxLength).WithName("notas");
    }
}
