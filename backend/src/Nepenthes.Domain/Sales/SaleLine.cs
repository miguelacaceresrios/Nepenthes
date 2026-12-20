using Nepenthes.Domain.Catalog;

namespace Nepenthes.Domain.Sales;

public sealed record SaleLine(Product Product, int Quantity);
