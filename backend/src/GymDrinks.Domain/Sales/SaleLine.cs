using GymDrinks.Domain.Catalog;

namespace GymDrinks.Domain.Sales;

public sealed record SaleLine(Product Product, int Quantity);
