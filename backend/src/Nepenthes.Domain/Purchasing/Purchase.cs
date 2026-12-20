using Nepenthes.Domain.Catalog;
using Nepenthes.Domain.Common;
using Nepenthes.Domain.Identity;
using Nepenthes.Domain.Inventory;

namespace Nepenthes.Domain.Purchasing;

/// <summary>
/// Compra de reabastecimiento. Se registra como recibida: suma stock y actualiza el costo promedio al crearse.
/// </summary>
public sealed class Purchase
{
    public const int InvoiceNumberMaxLength = 40;
    public const int NotesMaxLength = 500;
    public const int VoidReasonMaxLength = 250;
    public const int VoidReasonMinLength = 5;

    private readonly List<PurchaseItem> _items = [];
    private readonly List<InventoryMovement> _stockMovements = [];

    private Purchase()
    {
    }

    public int Id { get; private set; }
    public int SupplierId { get; private set; }
    public Supplier Supplier { get; private set; } = null!;
    public string? SupplierInvoiceNumber { get; private set; }
    public DateOnly PurchaseDate { get; private set; }
    public decimal Total { get; private set; }
    public string? Notes { get; private set; }
    public PurchaseStatus Status { get; private set; }
    public int RegisteredByUserId { get; private set; }
    public User RegisteredBy { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public DateTime? VoidedAt { get; private set; }
    public int? VoidedByUserId { get; private set; }
    public User? VoidedBy { get; private set; }
    public string? VoidReason { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyList<PurchaseItem> Items => _items;
    public IReadOnlyList<InventoryMovement> StockMovements => _stockMovements;

    public static Purchase Register(
        Supplier supplier,
        string? supplierInvoiceNumber,
        DateOnly purchaseDate,
        string? notes,
        IReadOnlyCollection<PurchaseLine> lines,
        int userId,
        DateTime registeredAt)
    {
        if (!supplier.IsActive)
        {
            throw new DomainException("supplier.inactive", $"El proveedor '{supplier.Name}' está inactivo.");
        }

        if (lines.Count == 0)
        {
            throw new DomainException("purchase.empty", "La compra debe tener al menos un producto.");
        }

        if (lines.GroupBy<PurchaseLine, Product>(line => line.Product, ReferenceEqualityComparer.Instance).Any(group => group.Count() > 1))
        {
            throw new DomainException("purchase.duplicate_product", "Un producto no puede aparecer más de una vez en la misma compra.");
        }

        var purchase = new Purchase
        {
            Supplier = supplier,
            SupplierInvoiceNumber = Guard.Optional(supplierInvoiceNumber, "número de factura", InvoiceNumberMaxLength),
            PurchaseDate = purchaseDate,
            Notes = Guard.Optional(notes, "notas", NotesMaxLength),
            Status = PurchaseStatus.Received,
            RegisteredByUserId = userId,
            CreatedAt = registeredAt,
        };

        var movementReason = purchase.SupplierInvoiceNumber is null
            ? $"Compra a {supplier.Name}"
            : $"Compra a {supplier.Name} (factura {purchase.SupplierInvoiceNumber})";

        foreach (var line in lines)
        {
            var item = new PurchaseItem(line.Product, line.Quantity, line.UnitCost);
            purchase._items.Add(item);

            var movement = line.Product.IncreaseStock(
                MovementType.PurchaseReceipt,
                item.Quantity,
                item.UnitCost,
                userId,
                registeredAt,
                Truncate(movementReason, InventoryMovement.ReasonMaxLength));
            purchase._stockMovements.Add(movement);
        }

        purchase.Total = purchase._items.Sum(item => item.LineTotal);
        return purchase;
    }

    /// <summary>
    /// Anula la compra retirando del inventario las unidades recibidas. Falla si ya se vendieron.
    /// Requiere que los productos de las líneas estén cargados.
    /// </summary>
    public void Void(int userId, string reason, DateTime voidedAt)
    {
        if (Status == PurchaseStatus.Voided)
        {
            throw new DomainException("purchase.already_voided", "La compra ya fue anulada.");
        }

        var trimmedReason = Guard.Required(reason, "motivo", VoidReasonMaxLength);
        if (trimmedReason.Length < VoidReasonMinLength)
        {
            throw new DomainException(
                "purchase.void_reason_too_short",
                $"Describe el motivo de la anulación (mínimo {VoidReasonMinLength} caracteres).");
        }

        foreach (var item in _items)
        {
            var movement = item.Product.ReversePurchaseReceipt(
                item.Quantity,
                item.UnitCost,
                userId,
                voidedAt,
                $"Anulación de la compra #{Id}");
            _stockMovements.Add(movement);
        }

        Status = PurchaseStatus.Voided;
        VoidedByUserId = userId;
        VoidedAt = voidedAt;
        VoidReason = trimmedReason;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
