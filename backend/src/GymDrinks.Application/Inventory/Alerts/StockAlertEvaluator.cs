using GymDrinks.Application.Common.Abstractions;
using GymDrinks.Application.Common.Time;
using GymDrinks.Domain.Catalog;
using GymDrinks.Domain.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GymDrinks.Application.Inventory.Alerts;

/// <summary>
/// Abre una alerta cuando un producto activo queda en o por debajo de su stock mínimo y la cierra al reponerse.
/// Solo agrega cambios al contexto; quien lo invoca guarda.
/// </summary>
public sealed class StockAlertEvaluator(IAppDbContext db, TimeProvider timeProvider)
{
    public async Task EvaluateAsync(IEnumerable<Product> products, CancellationToken cancellationToken)
    {
        var distinctProducts = products.Distinct(ReferenceEqualityComparer.Instance).Cast<Product>().ToList();
        var persistedIds = distinctProducts.Where(product => product.Id != 0).Select(product => product.Id).ToList();

        var openAlerts = persistedIds.Count == 0
            ? []
            : await db.StockAlerts
                .Where(alert => persistedIds.Contains(alert.ProductId) && alert.ResolvedAt == null)
                .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcDateTime();

        foreach (var product in distinctProducts)
        {
            var openAlert = product.Id == 0 ? null : openAlerts.FirstOrDefault(alert => alert.ProductId == product.Id);
            var needsAlert = product.IsActive && product.IsLowStock;

            if (needsAlert && openAlert is null)
            {
                db.StockAlerts.Add(new StockAlert(product, now));
            }
            else if (!needsAlert && openAlert is not null)
            {
                openAlert.Resolve(now);
            }
        }
    }
}
