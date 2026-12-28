using Nepenthes.Domain.Catalog;
using Nepenthes.Domain.Common;
using Nepenthes.Domain.Identity;
using Nepenthes.Domain.Inventory;

namespace Nepenthes.Domain.Sales;

/// <summary>
/// Venta del mostrador. Nunca se edita ni se elimina: una corrección es una anulación
/// más una venta nueva que la referencia mediante <see cref="ReplacesSaleId"/>.
/// </summary>
public sealed class Sale
{
    public const int VoidReasonMaxLength = 250;
    public const int VoidReasonMinLength = 5;

    private readonly List<SaleItem> _items = [];
    private readonly List<InventoryMovement> _stockMovements = [];

    private Sale()
    {
    }

    public int Id { get; private set; }
    public DateTime SoldAt { get; private set; }
    public int CashierId { get; private set; }
    public User Cashier { get; private set; } = null!;

    /// <summary>Turno en que se cobró. Es nulo en las ventas anteriores a que existieran los turnos.</summary>
    public int? CashShiftId { get; private set; }
    public CashShift? CashShift { get; private set; }

    public PaymentMethod PaymentMethod { get; private set; }
    public decimal Total { get; private set; }
    public decimal? AmountReceived { get; private set; }
    public decimal? ChangeGiven { get; private set; }
    public SaleStatus Status { get; private set; }
    public DateTime? VoidedAt { get; private set; }
    public int? VoidedByUserId { get; private set; }
    public User? VoidedBy { get; private set; }
    public string? VoidReason { get; private set; }
    public int? ReplacesSaleId { get; private set; }
    public Sale? ReplacesSale { get; private set; }

    /// <summary>Identifica el intento de cobro: repetirlo por una falla de red no crea otra venta.</summary>
    public Guid? RequestId { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyList<SaleItem> Items => _items;
    public IReadOnlyList<InventoryMovement> StockMovements => _stockMovements;

    public string Number => FormatNumber(Id);

    public static string FormatNumber(int id) => $"V-{id:D6}";

    /// <summary>
    /// Crea la venta, congela precio y costo de cada producto y descuenta el stock.
    /// Las líneas repetidas del mismo producto se agrupan.
    /// </summary>
    public static Sale Create(
        int cashierId,
        DateTime soldAt,
        IEnumerable<SaleLine> lines,
        PaymentMethod paymentMethod,
        decimal? amountReceived,
        int? replacesSaleId = null,
        Guid? requestId = null)
    {
        var sale = new Sale
        {
            CashierId = cashierId,
            SoldAt = soldAt,
            Status = SaleStatus.Completed,
            ReplacesSaleId = replacesSaleId,
            RequestId = requestId,
        };

        foreach (var group in lines.GroupBy<SaleLine, Product>(line => line.Product, ReferenceEqualityComparer.Instance))
        {
            var product = group.Key;
            var quantity = group.Sum(line => Guard.Positive(line.Quantity, "cantidad"));

            sale._items.Add(new SaleItem(product, quantity));

            var movement = product.DecreaseStock(MovementType.Sale, quantity, cashierId, soldAt);
            sale._stockMovements.Add(movement);
        }

        if (sale._items.Count == 0)
        {
            throw new DomainException("sale.empty", "La venta debe tener al menos un producto.");
        }

        sale.Total = sale._items.Sum(item => item.LineTotal);
        sale.RegisterPayment(paymentMethod, amountReceived);
        return sale;
    }

    /// <summary>
    /// Anula la venta y devuelve al inventario las unidades vendidas al costo con que salieron.
    /// Requiere que los productos de las líneas estén cargados.
    /// </summary>
    public void Void(int userId, string reason, DateTime voidedAt)
    {
        if (Status == SaleStatus.Voided)
        {
            throw new DomainException("sale.already_voided", "La venta ya fue anulada.");
        }

        var trimmedReason = Guard.Required(reason, "motivo", VoidReasonMaxLength);
        if (trimmedReason.Length < VoidReasonMinLength)
        {
            throw new DomainException(
                "sale.void_reason_too_short",
                $"Describe el motivo de la anulación (mínimo {VoidReasonMinLength} caracteres).");
        }

        foreach (var item in _items)
        {
            var movement = item.Product.IncreaseStock(
                MovementType.SaleVoid,
                item.Quantity,
                item.UnitCost,
                userId,
                voidedAt,
                $"Anulación de la venta {Number}");
            _stockMovements.Add(movement);
        }

        Status = SaleStatus.Voided;
        VoidedByUserId = userId;
        VoidedAt = voidedAt;
        VoidReason = trimmedReason;
    }

    internal void AssignTo(CashShift shift) => CashShift = shift;

    private void RegisterPayment(PaymentMethod paymentMethod, decimal? amountReceived)
    {
        if (!Enum.IsDefined(paymentMethod))
        {
            throw new DomainException("sale.invalid_payment_method", "Método de pago no válido.");
        }

        PaymentMethod = paymentMethod;

        if (paymentMethod != PaymentMethod.Cash)
        {
            return;
        }

        var received = amountReceived ?? Total;
        if (received < Total)
        {
            throw new DomainException("sale.insufficient_payment", "El monto recibido es menor al total de la venta.");
        }

        AmountReceived = received;
        ChangeGiven = received - Total;
    }
}
