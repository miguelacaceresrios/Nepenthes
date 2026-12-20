using FluentValidation;
using Nepenthes.Application.Reports.Calculations;
using Nepenthes.Application.Reports.Export;
using Nepenthes.Domain.Inventory;

namespace Nepenthes.Application.Reports;

/// <summary>Rango en días locales del negocio. Si se omite, se usan los últimos 30 días.</summary>
public record ReportRangeQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public ReportGranularity Granularity { get; init; } = ReportGranularity.Day;
    public int Top { get; init; } = 10;
}

public sealed record ReportExportQuery : ReportRangeQuery
{
    public ReportKind Report { get; init; }
    public ExportFormat Format { get; init; } = ExportFormat.Xlsx;
}

public enum ReportKind
{
    Sales = 1,
    TopProducts = 2,
    Profit = 3,
    InventoryRotation = 4,
    LowStock = 5,
}

public sealed record ReportPeriodDto(DateOnly From, DateOnly To, int Days);

public sealed record DashboardDto(
    ReportPeriodDto Period,
    ProfitSummary Summary,
    ProfitSummary PreviousSummary,
    IReadOnlyList<SalesPeriodPoint> SalesSeries,
    IReadOnlyList<TopProductRow> TopProducts,
    IReadOnlyList<PaymentMethodBreakdown> PaymentMethods,
    int LowStockCount,
    int OpenAlertCount);

public sealed record SalesReportDto(
    ReportPeriodDto Period,
    ReportGranularity Granularity,
    ProfitSummary Summary,
    IReadOnlyList<SalesPeriodPoint> Series,
    IReadOnlyList<PaymentMethodBreakdown> PaymentMethods);

public sealed record TopProductsReportDto(ReportPeriodDto Period, IReadOnlyList<TopProductRow> Products);

public sealed record StockLossRow(
    DateTime OccurredAt,
    int ProductId,
    string ProductName,
    MovementType Type,
    int Quantity,
    decimal UnitCost,
    decimal TotalCost,
    string? Reason);

public sealed record ProfitReportDto(
    ReportPeriodDto Period,
    ProfitSummary Summary,
    IReadOnlyList<CategoryProfitRow> ByCategory,
    IReadOnlyList<StockLossRow> Losses);

public sealed record InventoryRotationReportDto(
    ReportPeriodDto Period,
    decimal CurrentInventoryValue,
    IReadOnlyList<InventoryRotationRow> Products);

public sealed record LowStockRow(
    int ProductId,
    string Sku,
    string ProductName,
    string CategoryName,
    string BrandName,
    int CurrentStock,
    int MinimumStock,
    int SuggestedOrderQuantity,
    DateTime? AlertSince);

public sealed class ReportRangeQueryValidator : AbstractValidator<ReportRangeQuery>
{
    public const int MaxRangeDays = 1100;

    public ReportRangeQueryValidator()
    {
        RuleFor(query => query.Granularity).IsInEnum().WithName("agrupación");
        RuleFor(query => query.Top).InclusiveBetween(1, 100).WithName("cantidad de productos");
        RuleFor(query => query.From)
            .GreaterThanOrEqualTo(new DateOnly(2000, 1, 1))
            .When(query => query.From is not null)
            .WithName("fecha inicial");
        RuleFor(query => query.To)
            .GreaterThanOrEqualTo(query => query.From)
            .When(query => query.From is not null && query.To is not null)
            .WithMessage("La fecha final debe ser igual o posterior a la inicial.");
        RuleFor(query => query)
            .Must(query => query.From is null || query.To is null || query.To.Value.DayNumber - query.From.Value.DayNumber < MaxRangeDays)
            .WithName("rango")
            .WithMessage($"El rango de fechas no puede superar {MaxRangeDays} días.");
    }
}

public sealed class ReportExportQueryValidator : AbstractValidator<ReportExportQuery>
{
    public ReportExportQueryValidator()
    {
        Include(new ReportRangeQueryValidator());
        RuleFor(query => query.Report).IsInEnum().WithName("reporte");
        RuleFor(query => query.Format).IsInEnum().WithName("formato");
    }
}
