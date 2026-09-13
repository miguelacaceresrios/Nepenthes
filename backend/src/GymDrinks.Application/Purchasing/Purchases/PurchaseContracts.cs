using FluentValidation;
using GymDrinks.Application.Common.Paging;
using GymDrinks.Application.Common.Validation;
using GymDrinks.Domain.Purchasing;

namespace GymDrinks.Application.Purchasing.Purchases;

public sealed record RegisterPurchaseRequest(
    int SupplierId,
    string? SupplierInvoiceNumber,
    DateOnly PurchaseDate,
    string? Notes,
    IReadOnlyList<PurchaseItemRequest> Items);

public sealed record PurchaseItemRequest(int ProductId, int Quantity, decimal UnitCost);

public sealed record VoidPurchaseRequest(string Reason);

public sealed record PurchaseSearchQuery : PageQuery
{
    public int? SupplierId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public PurchaseStatus? Status { get; init; }
}

public sealed record PurchaseSummaryDto(
    int Id,
    DateOnly PurchaseDate,
    int SupplierId,
    string SupplierName,
    string? SupplierInvoiceNumber,
    decimal Total,
    int ItemCount,
    PurchaseStatus Status,
    string RegisteredByName,
    DateTime CreatedAt);

public sealed record PurchaseItemDto(
    int ProductId,
    string ProductName,
    string Sku,
    int Quantity,
    decimal UnitCost,
    decimal LineTotal);

public sealed record PurchaseDetailDto(
    int Id,
    DateOnly PurchaseDate,
    int SupplierId,
    string SupplierName,
    string? SupplierInvoiceNumber,
    string? Notes,
    decimal Total,
    PurchaseStatus Status,
    string RegisteredByName,
    DateTime CreatedAt,
    DateTime? VoidedAt,
    string? VoidedByName,
    string? VoidReason,
    IReadOnlyList<PurchaseItemDto> Items);

public sealed class RegisterPurchaseRequestValidator : AbstractValidator<RegisterPurchaseRequest>
{
    public const int MaxLines = 100;

    public RegisterPurchaseRequestValidator(TimeProvider timeProvider)
    {
        RuleFor(request => request.SupplierId).GreaterThan(0).WithName("proveedor");
        RuleFor(request => request.SupplierInvoiceNumber).MaximumLength(Purchase.InvoiceNumberMaxLength).WithName("número de factura");
        RuleFor(request => request.Notes).MaximumLength(Purchase.NotesMaxLength).WithName("notas");

        // Se permite un día de margen para no rechazar compras registradas cerca de medianoche en otra zona horaria.
        RuleFor(request => request.PurchaseDate)
            .Must(date => date <= DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime).AddDays(1))
            .WithMessage("La fecha de compra no puede ser futura.")
            .GreaterThan(new DateOnly(2000, 1, 1))
            .WithName("fecha de compra");

        RuleFor(request => request.Items)
            .NotEmpty().WithMessage("Agrega al menos un producto a la compra.")
            .Must(items => items is null || items.Count <= MaxLines).WithMessage($"Una compra admite máximo {MaxLines} líneas.")
            .Must(items => items is null || items.Select(item => item.ProductId).Distinct().Count() == items.Count)
            .WithMessage("Un producto no puede aparecer más de una vez en la misma compra.");

        RuleForEach(request => request.Items).ChildRules(item =>
        {
            item.RuleFor(line => line.ProductId).GreaterThan(0).WithName("producto");
            item.RuleFor(line => line.Quantity).InclusiveBetween(1, 100_000).WithName("cantidad");
            item.RuleFor(line => line.UnitCost)
                .InclusiveBetween(0, 100_000_000m)
                .PrecisionScale(18, 4, ignoreTrailingZeros: true)
                .WithName("costo unitario");
        });
    }
}

public sealed class VoidPurchaseRequestValidator : AbstractValidator<VoidPurchaseRequest>
{
    public VoidPurchaseRequestValidator()
    {
        RuleFor(request => request.Reason)
            .ValidReason(Purchase.VoidReasonMinLength, Purchase.VoidReasonMaxLength)
            .WithName("motivo");
    }
}

public sealed class PurchaseSearchQueryValidator : PageQueryValidator<PurchaseSearchQuery>
{
    public PurchaseSearchQueryValidator()
    {
        RuleFor(query => query.Status).IsInEnum().WithName("estado");
        RuleFor(query => query.To)
            .GreaterThanOrEqualTo(query => query.From)
            .When(query => query.From is not null && query.To is not null)
            .WithMessage("La fecha final debe ser igual o posterior a la inicial.");
    }
}
