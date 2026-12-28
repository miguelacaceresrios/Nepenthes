using Nepenthes.Domain.Common;
using Nepenthes.Domain.Identity;

namespace Nepenthes.Domain.Sales;

public enum CashMovementType
{
    In = 1,
    Out = 2,

    /// <summary>Devolución de una venta que pertenece a un turno ya cerrado. Solo la crea el sistema.</summary>
    Refund = 3,
}

/// <summary>Efectivo que entra o sale de la caja sin ser una venta del turno. Es inmutable.</summary>
public sealed class CashMovement
{
    public const int ReasonMinLength = 5;
    public const int ReasonMaxLength = 250;

    private CashMovement()
    {
    }

    internal CashMovement(CashMovementType type, decimal amount, string reason, int userId, DateTime occurredAt, Sale? sale)
    {
        if (amount <= 0)
        {
            throw new DomainException("validation.not_positive", "El campo 'monto' debe ser mayor que cero.");
        }

        Type = type;
        Amount = amount;
        Reason = Guard.Required(reason, "motivo", ReasonMaxLength);
        UserId = userId;
        OccurredAt = occurredAt;
        Sale = sale;
    }

    public int Id { get; private set; }
    public int CashShiftId { get; private set; }
    public CashShift CashShift { get; private set; } = null!;
    public CashMovementType Type { get; private set; }

    /// <summary>Siempre positivo; el sentido lo da <see cref="Type"/>.</summary>
    public decimal Amount { get; private set; }
    public string Reason { get; private set; } = null!;
    public int? SaleId { get; private set; }
    public Sale? Sale { get; private set; }
    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public DateTime OccurredAt { get; private set; }
}
