using Nepenthes.Domain.Common;
using Nepenthes.Domain.Identity;

namespace Nepenthes.Domain.Sales;

/// <summary>
/// Turno de caja de un cajero: empieza con una base, acumula lo que entra y sale en efectivo y termina con un conteo.
/// Una vez cerrado no vuelve a cambiar.
/// </summary>
public sealed class CashShift
{
    public const int NoteMaxLength = 250;

    private readonly List<CashMovement> _movements = [];

    private CashShift()
    {
    }

    public int Id { get; private set; }
    public int CashierId { get; private set; }
    public User Cashier { get; private set; } = null!;
    public DateTime OpenedAt { get; private set; }
    public decimal OpeningAmount { get; private set; }

    /// <summary>Efectivo que debería haber. Se actualiza con cada venta y movimiento, y se congela al cerrar.</summary>
    public decimal ExpectedAmount { get; private set; }

    /// <summary>
    /// Ventas vigentes de cualquier método de pago. Contarlas todas hace que cada venta modifique el turno:
    /// así una venta con tarjeta que coincide con el cierre también choca por RowVersion.
    /// </summary>
    public int SalesCount { get; private set; }

    public DateTime? ClosedAt { get; private set; }
    public int? ClosedByUserId { get; private set; }
    public User? ClosedBy { get; private set; }
    public decimal? CountedAmount { get; private set; }
    public string? Note { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyList<CashMovement> Movements => _movements;

    public bool IsOpen => ClosedAt is null;

    /// <summary>Positiva si sobra dinero, negativa si falta.</summary>
    public decimal? Difference => CountedAmount - ExpectedAmount;

    public static string FormatNumber(int id) => $"T-{id:D6}";

    public static CashShift Open(int cashierId, decimal openingAmount, DateTime openedAt)
    {
        var amount = Guard.NonNegative(openingAmount, "base");
        return new CashShift
        {
            CashierId = cashierId,
            OpenedAt = openedAt,
            OpeningAmount = amount,
            ExpectedAmount = amount,
        };
    }

    public void RegisterSale(Sale sale)
    {
        EnsureOpen();
        sale.AssignTo(this);
        SalesCount++;
        if (sale.PaymentMethod == PaymentMethod.Cash)
        {
            ExpectedAmount += sale.Total;
        }
    }

    /// <summary>Descuenta una venta de este mismo turno que se anuló antes del cierre.</summary>
    public void RemoveSale(Sale sale)
    {
        EnsureOpen();
        SalesCount--;
        if (sale.PaymentMethod == PaymentMethod.Cash)
        {
            Withdraw(sale.Total);
        }
    }

    /// <summary>Devuelve el efectivo de una venta de otro turno, que ya cerró y no se toca.</summary>
    public void RefundSale(Sale sale, int userId, DateTime occurredAt)
    {
        EnsureOpen();
        Withdraw(sale.Total);
        _movements.Add(new CashMovement(
            CashMovementType.Refund, sale.Total, $"Anulación de la venta {sale.Number}", userId, occurredAt, sale));
    }

    public CashMovement AddMovement(CashMovementType type, decimal amount, string reason, int userId, DateTime occurredAt)
    {
        EnsureOpen();
        if (type is not (CashMovementType.In or CashMovementType.Out))
        {
            throw new DomainException("cash_shift.invalid_movement", "Tipo de movimiento de caja no válido.");
        }

        var movement = new CashMovement(type, amount, reason, userId, occurredAt, sale: null);
        if (type == CashMovementType.In)
        {
            ExpectedAmount += amount;
        }
        else
        {
            Withdraw(amount);
        }

        _movements.Add(movement);
        return movement;
    }

    public void Close(decimal countedAmount, string? note, int userId, DateTime closedAt)
    {
        EnsureOpen();
        CountedAmount = Guard.NonNegative(countedAmount, "efectivo contado");
        Note = Guard.Optional(note, "nota", NoteMaxLength);
        ClosedByUserId = userId;
        ClosedAt = closedAt;
    }

    private void Withdraw(decimal amount)
    {
        if (amount > ExpectedAmount)
        {
            throw new DomainException("cash_shift.insufficient_cash", "No hay suficiente efectivo en la caja para esta salida.");
        }

        ExpectedAmount -= amount;
    }

    private void EnsureOpen()
    {
        if (!IsOpen)
        {
            throw new DomainException("cash_shift.closed", "Este turno de caja ya está cerrado.");
        }
    }
}
