using FluentValidation;
using Nepenthes.Application.Common.Paging;
using Nepenthes.Application.Common.Validation;
using Nepenthes.Domain.Sales;

namespace Nepenthes.Application.Sales;

public sealed record RegisterSaleRequest(
    IReadOnlyList<SaleItemRequest> Items,
    PaymentMethod PaymentMethod,
    decimal? AmountReceived,
    int? ReplacesSaleId,
    Guid? RequestId = null);

public sealed record SaleItemRequest(int ProductId, int Quantity);

public sealed record VoidSaleRequest(string Reason);

public sealed record SaleSearchQuery : PageQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public SaleStatus? Status { get; init; }
    public PaymentMethod? PaymentMethod { get; init; }
    public int? CashierId { get; init; }
}

public sealed record SaleSummaryDto(
    int Id,
    string Number,
    DateTime SoldAt,
    int CashierId,
    string CashierName,
    PaymentMethod PaymentMethod,
    decimal Total,
    int UnitCount,
    SaleStatus Status,
    bool CanVoid);

public sealed record SaleTotalsDto(int CompletedCount, decimal CompletedTotal, int VoidedCount);

public sealed record SaleSearchResult(PagedResult<SaleSummaryDto> Page, SaleTotalsDto Totals);

public sealed record SaleItemDto(int ProductId, string ProductName, int Quantity, decimal UnitPrice, decimal LineTotal);

public sealed record SaleDetailDto(
    int Id,
    string Number,
    DateTime SoldAt,
    int CashierId,
    string CashierName,
    PaymentMethod PaymentMethod,
    decimal Total,
    decimal? AmountReceived,
    decimal? ChangeGiven,
    SaleStatus Status,
    DateTime? VoidedAt,
    string? VoidedByName,
    string? VoidReason,
    int? ReplacesSaleId,
    string? ReplacesSaleNumber,
    int? ReplacedBySaleId,
    string? ReplacedBySaleNumber,
    IReadOnlyList<SaleItemDto> Items,
    bool CanVoid);

public sealed class RegisterSaleRequestValidator : AbstractValidator<RegisterSaleRequest>
{
    public const int MaxLines = 50;
    public const int MaxQuantityPerLine = 999;

    public RegisterSaleRequestValidator()
    {
        RuleFor(request => request.Items)
            .NotEmpty().WithMessage("Agrega al menos un producto a la venta.")
            .Must(items => items is null || items.Count <= MaxLines).WithMessage($"Una venta admite máximo {MaxLines} líneas.");

        RuleForEach(request => request.Items).ChildRules(item =>
        {
            item.RuleFor(line => line.ProductId).GreaterThan(0).WithName("producto");
            item.RuleFor(line => line.Quantity).InclusiveBetween(1, MaxQuantityPerLine).WithName("cantidad");
        });

        RuleFor(request => request.PaymentMethod).IsInEnum().WithName("método de pago");

        RuleFor(request => request.AmountReceived)
            .GreaterThanOrEqualTo(0)
            .LessThanOrEqualTo(100_000_000m)
            .When(request => request.AmountReceived is not null)
            .WithName("monto recibido");

        RuleFor(request => request.ReplacesSaleId)
            .GreaterThan(0)
            .When(request => request.ReplacesSaleId is not null)
            .WithName("venta corregida");

        RuleFor(request => request.RequestId)
            .NotEqual(Guid.Empty)
            .WithName("identificador del cobro");
    }
}

public sealed class VoidSaleRequestValidator : AbstractValidator<VoidSaleRequest>
{
    public VoidSaleRequestValidator()
    {
        RuleFor(request => request.Reason)
            .ValidReason(Sale.VoidReasonMinLength, Sale.VoidReasonMaxLength)
            .WithName("motivo");
    }
}

public sealed class SaleSearchQueryValidator : PageQueryValidator<SaleSearchQuery>
{
    public SaleSearchQueryValidator()
    {
        RuleFor(query => query.Status).IsInEnum().WithName("estado");
        RuleFor(query => query.PaymentMethod).IsInEnum().WithName("método de pago");
        RuleFor(query => query.To)
            .GreaterThanOrEqualTo(query => query.From)
            .When(query => query.From is not null && query.To is not null)
            .WithMessage("La fecha final debe ser igual o posterior a la inicial.");
    }
}
