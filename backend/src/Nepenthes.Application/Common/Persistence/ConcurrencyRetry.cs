using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Application.Common.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Nepenthes.Application.Common.Persistence;

/// <summary>
/// Reintenta operaciones que modifican stock cuando otra transacción cambió las mismas filas
/// (detectado por RowVersion). La operación debe volver a leer sus entidades en cada intento.
/// En cada ronda gana al menos una transacción, así que el tope tiene que superar las cajas que venden
/// el mismo producto a la vez; la espera aleatoria evita que las demás vuelvan a chocar juntas.
/// </summary>
public static class ConcurrencyRetry
{
    private const int MaxAttempts = 12;
    private const int MaxDelayMilliseconds = 40;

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
                await Task.Delay(Random.Shared.Next(1, MaxDelayMilliseconds));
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
