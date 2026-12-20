using FluentValidation;
using Nepenthes.Application.Common.Paging;
using Nepenthes.Application.Common.Validation;
using Nepenthes.Domain.Inventory;

namespace Nepenthes.Application.Inventory.Movements;

public sealed record InventoryMovementDto(
    long Id,
    DateTime OccurredAt,
    int ProductId,
    string ProductName,
    string Sku,
    MovementType Type,
    int Quantity,
    int StockBefore,
    int StockAfter,
    decimal UnitCost,
    string? Reason,
    int? SaleId,
    string? SaleNumber,
    int? PurchaseId,
    string UserName);

public sealed record MovementSearchQuery : PageQuery
{
    public int? ProductId { get; init; }
    public MovementType? Type { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
}

public enum StockAdjustmentKind
{
    /// <summary>Entrada manual (sin compra asociada).</summary>
    Entry = 1,

    /// <summary>Salida manual (consumo interno, devolución al proveedor, etc.).</summary>
    Exit = 2,

    /// <summary>Producto dañado, vencido o perdido.</summary>
    Waste = 3,

    /// <summary>Conteo físico: <c>Quantity</c> es el stock contado y el sistema calcula la diferencia.</summary>
    PhysicalCount = 4,
}

public sealed record StockAdjustmentRequest(int ProductId, StockAdjustmentKind Kind, int Quantity, string Reason);

public sealed record StockAdjustmentResultDto(int ProductId, int StockBefore, int StockAfter, MovementType MovementType);

public sealed class MovementSearchQueryValidator : PageQueryValidator<MovementSearchQuery>
{
    public MovementSearchQueryValidator()
    {
        RuleFor(query => query.Type).IsInEnum().WithName("tipo");
        RuleFor(query => query.To)
            .GreaterThanOrEqualTo(query => query.From)
            .When(query => query.From is not null && query.To is not null)
            .WithMessage("La fecha final debe ser igual o posterior a la inicial.");
    }
}

public sealed class StockAdjustmentRequestValidator : AbstractValidator<StockAdjustmentRequest>
{
    public StockAdjustmentRequestValidator()
    {
        RuleFor(request => request.ProductId).GreaterThan(0).WithName("producto");
        RuleFor(request => request.Kind).IsInEnum().WithName("tipo de ajuste");
        RuleFor(request => request.Quantity)
            .GreaterThan(0)
            .When(request => request.Kind != StockAdjustmentKind.PhysicalCount)
            .WithName("cantidad");
        RuleFor(request => request.Quantity)
            .GreaterThanOrEqualTo(0)
            .When(request => request.Kind == StockAdjustmentKind.PhysicalCount)
            .WithName("stock contado");
        RuleFor(request => request.Quantity).LessThanOrEqualTo(100_000).WithName("cantidad");
        RuleFor(request => request.Reason).ValidReason(5, InventoryMovement.ReasonMaxLength).WithName("motivo");
    }
}
