using GymDrinks.Application.Common.Abstractions;
using GymDrinks.Application.Common.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace GymDrinks.Application.Common.Persistence;

/// <summary>
/// Reintenta operaciones que modifican stock cuando otra transacción cambió las mismas filas
/// (detectado por RowVersion). La operación debe volver a leer sus entidades en cada intento.
/// </summary>
public static class ConcurrencyRetry
{
    private const int MaxAttempts = 3;

    public static async Task<T> ExecuteAsync<T>(IAppDbContext db, Func<Task<T>> operation)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxAttempts)
            {
                db.ChangeTracker.Clear();
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();
                throw new ConflictException(
                    "concurrency_conflict",
                    "Otro usuario modificó los mismos datos al mismo tiempo. Intenta de nuevo.");
            }
        }
    }
}
