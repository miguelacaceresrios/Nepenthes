using FluentValidation;
using Nepenthes.Domain.Catalog;

namespace Nepenthes.Application.Inventory.Catalogs;

public sealed record CategoryDto(int Id, string Name, string? Description, bool IsActive, int ProductCount);

public sealed record SaveCategoryRequest(string Name, string? Description);

public sealed record BrandDto(int Id, string Name, bool IsActive, int ProductCount);

public sealed record SaveBrandRequest(string Name);

public sealed record UnitOfMeasureDto(int Id, string Name, string Abbreviation, bool IsActive, int ProductCount);

public sealed record SaveUnitOfMeasureRequest(string Name, string Abbreviation);

public sealed class SaveCategoryRequestValidator : AbstractValidator<SaveCategoryRequest>
{
    public SaveCategoryRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(Category.NameMaxLength).WithName("nombre");
        RuleFor(request => request.Description).MaximumLength(Category.DescriptionMaxLength).WithName("descripción");
    }
}

public sealed class SaveBrandRequestValidator : AbstractValidator<SaveBrandRequest>
{
    public SaveBrandRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(Brand.NameMaxLength).WithName("nombre");
    }
}

public sealed class SaveUnitOfMeasureRequestValidator : AbstractValidator<SaveUnitOfMeasureRequest>
{
    public SaveUnitOfMeasureRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(UnitOfMeasure.NameMaxLength).WithName("nombre");
        RuleFor(request => request.Abbreviation).NotEmpty().MaximumLength(UnitOfMeasure.AbbreviationMaxLength).WithName("abreviatura");
    }
}
