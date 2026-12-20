using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Nepenthes.Application.Common.Time;

/// <summary>
/// Datos del negocio en caché y conversión entre fechas locales del gimnasio y UTC.
/// Toda fecha se guarda en UTC; los "días" de los reportes y filtros son días locales del gimnasio.
/// </summary>
public sealed class BusinessCalendar(IAppDbContext db, IMemoryCache cache, TimeProvider timeProvider)
{
    private const string CacheKey = "business-settings";

    private static readonly BusinessSettingsSnapshot Fallback = new(
        "Gimnasio",
        null,
        null,
        null,
        "COP",
        TimeZoneInfo.Utc,
        null);

    public async Task<BusinessSettingsSnapshot> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var snapshot = await cache.GetOrCreateAsync(CacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);

            var settings = await db.BusinessSettings.AsNoTracking().FirstOrDefaultAsync(item => item.Id == BusinessSettings.SingletonId, cancellationToken);
            if (settings is null)
            {
                return Fallback;
            }

            var timeZone = TimeZoneInfo.TryFindSystemTimeZoneById(settings.TimeZoneId, out var found) ? found : TimeZoneInfo.Utc;
            return new BusinessSettingsSnapshot(
                settings.BusinessName,
                settings.TaxId,
                settings.Address,
                settings.Phone,
                settings.CurrencyCode,
                timeZone,
                settings.TicketFooter);
        });

        return snapshot ?? Fallback;
    }

    public void Invalidate() => cache.Remove(CacheKey);

    public async Task<TimeZoneInfo> GetTimeZoneAsync(CancellationToken cancellationToken) =>
        (await GetSettingsAsync(cancellationToken)).TimeZone;

    public async Task<DateOnly> GetTodayAsync(CancellationToken cancellationToken)
    {
        var timeZone = await GetTimeZoneAsync(cancellationToken);
        return ToLocalDate(timeProvider.GetUtcDateTime(), timeZone);
    }

    public static DateOnly ToLocalDate(DateTime utc, TimeZoneInfo timeZone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), timeZone));

    /// <summary>
    /// Instante UTC en que empieza el día local indicado. Si la medianoche no existe por un cambio de horario,
    /// se toma la primera hora válida del día.
    /// </summary>
    public static DateTime StartOfDayUtc(DateOnly date, TimeZoneInfo timeZone)
    {
        var localMidnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        while (timeZone.IsInvalidTime(localMidnight))
        {
            localMidnight = localMidnight.AddMinutes(30);
        }

        return TimeZoneInfo.ConvertTimeToUtc(localMidnight, timeZone);
    }

    /// <summary>Rango [desde, hasta) en UTC que cubre los días locales completos entre ambas fechas.</summary>
    public static UtcRange ToUtcRange(DateOnly from, DateOnly to, TimeZoneInfo timeZone) =>
        new(StartOfDayUtc(from, timeZone), StartOfDayUtc(to.AddDays(1), timeZone));
}

public sealed record BusinessSettingsSnapshot(
    string BusinessName,
    string? TaxId,
    string? Address,
    string? Phone,
    string CurrencyCode,
    TimeZoneInfo TimeZone,
    string? TicketFooter);

public readonly record struct UtcRange(DateTime FromUtc, DateTime ToUtcExclusive);
