using FluentValidation;
using Nepenthes.Application.Common.Paging;
using Nepenthes.Application.Common.Validation;
using Nepenthes.Domain.Sales;

namespace Nepenthes.Application.Sales.CashShifts;

public sealed record OpenCashShiftRequest(decimal OpeningAmount);

public sealed record CashMovementRequest(CashMovementType Type, decimal Amount, string Reason);

public sealed record CloseCashShiftRequest(decimal CountedAmount, string? Note);

public sealed record CashShiftSearchQuery : PageQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public int? CashierId { get; init; }
}

/// <param name="ExpectedAmount">Nulo en el turno abierto de quien consulta: primero cuenta y después compara.</param>
public sealed record CashShiftDto(
    int Id,
    string Number,
    int CashierId,
    string CashierName,
    DateTime OpenedAt,
    decimal OpeningAmount,
    int SalesCount,
    DateTime? ClosedAt,
    string? ClosedByName,
    decimal? ExpectedAmount,
    decimal? CountedAmount,
    decimal? Difference,
    string? Note);

public sealed record CashMovementDto(
    int Id, DateTime OccurredAt, CashMovementType Type, decimal Amount, string Reason, string UserName);

public sealed record CashShiftMethodTotalDto(PaymentMethod PaymentMethod, int SalesCount, decimal Total);

/// <param name="Totals">Nulo por la misma razón que <see cref="CashShiftDto.ExpectedAmount"/>.</param>
public sealed record CashShiftDetailDto(
    CashShiftDto Shift,
    IReadOnlyList<CashShiftMethodTotalDto>? Totals,
    IReadOnlyList<CashMovementDto> Movements);

public sealed class OpenCashShiftRequestValidator : AbstractValidator<OpenCashShiftRequest>
{
    internal const decimal MaxAmount = 100_000_000m;

    public OpenCashShiftRequestValidator()
    {
        RuleFor(request => request.OpeningAmount).InclusiveBetween(0, MaxAmount).PrecisionScale(18, 2, true).WithName("base");
    }
}

public sealed class CashMovementRequestValidator : AbstractValidator<CashMovementRequest>
{
    public CashMovementRequestValidator()
    {
        RuleFor(request => request.Type)
            .Must(type => type is CashMovementType.In or CashMovementType.Out)
            .WithMessage("Elige si el efectivo entra o sale.");
        RuleFor(request => request.Amount)
            .GreaterThan(0)
            .LessThanOrEqualTo(OpenCashShiftRequestValidator.MaxAmount)
            .PrecisionScale(18, 2, true)
            .WithName("monto");
        RuleFor(request => request.Reason)
            .ValidReason(CashMovement.ReasonMinLength, CashMovement.ReasonMaxLength)
            .WithName("motivo");
    }
}

public sealed class CloseCashShiftRequestValidator : AbstractValidator<CloseCashShiftRequest>
{
    public CloseCashShiftRequestValidator()
    {
        RuleFor(request => request.CountedAmount)
            .InclusiveBetween(0, OpenCashShiftRequestValidator.MaxAmount)
            .PrecisionScale(18, 2, true)
            .WithName("efectivo contado");
        RuleFor(request => request.Note).MaximumLength(CashShift.NoteMaxLength).WithName("nota");
    }
}

public sealed class CashShiftSearchQueryValidator : PageQueryValidator<CashShiftSearchQuery>
{
    public CashShiftSearchQueryValidator()
    {
        RuleFor(query => query.To)
            .GreaterThanOrEqualTo(query => query.From)
            .When(query => query.From is not null && query.To is not null)
            .WithMessage("La fecha final debe ser igual o posterior a la inicial.");
    }
}
