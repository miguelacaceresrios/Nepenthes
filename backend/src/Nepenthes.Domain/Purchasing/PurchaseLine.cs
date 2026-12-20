using Nepenthes.Domain.Catalog;

namespace Nepenthes.Domain.Purchasing;

public sealed record PurchaseLine(Product Product, int Quantity, decimal UnitCost);

public enum PurchaseStatus
{
    Received = 1,
    Voided = 2,
}
