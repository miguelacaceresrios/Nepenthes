using Nepenthes.Domain.Inventory;
using Nepenthes.Domain.Sales;

namespace Nepenthes.Application.Reports.Calculations;

/// <summary>Línea de una venta completada, con precio y costo congelados.</summary>
public sealed record SaleLineRecord(
    int SaleId,
    DateTime SoldAtUtc,
    int ProductId,
    string ProductName,
    string CategoryName,
    int Quantity,
    decimal UnitPrice,
    decimal UnitCost,
    PaymentMethod PaymentMethod);

/// <summary>Salida de inventario que no generó ingreso (merma o ajuste negativo). Cantidad en positivo.</summary>
public sealed record StockLossRecord(
    int ProductId,
    string ProductName,
    DateTime OccurredAtUtc,
    MovementType Type,
    int Quantity,
    decimal UnitCost,
    string? Reason);

public sealed record ProductStockSnapshot(
    int ProductId,
    string Sku,
    string ProductName,
    string CategoryName,
    decimal CostPrice,
    int OpeningStock,
    int ClosingStock,
    int CurrentStock,
    int MinimumStock,
    bool IsActive);

public enum ReportGranularity
{
    Day = 1,
    Week = 2,
    Month = 3,
}
