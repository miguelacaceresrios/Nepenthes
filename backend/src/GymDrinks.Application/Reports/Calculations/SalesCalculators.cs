using GymDrinks.Application.Common.Time;
using GymDrinks.Domain.Sales;

namespace GymDrinks.Application.Reports.Calculations;

public sealed record SalesPeriodPoint(DateOnly PeriodStart, decimal Revenue, decimal GrossProfit, int SalesCount, int UnitsSold);

public sealed record TopProductRow(
    int ProductId,
    string ProductName,
    string CategoryName,
    int UnitsSold,
    decimal Revenue,
    decimal GrossProfit,
    decimal RevenueSharePercent);

public sealed record PaymentMethodBreakdown(PaymentMethod PaymentMethod, int SalesCount, decimal Revenue, decimal RevenueSharePercent);

public static class SalesCalculators
{
    /// <summary>
    /// Serie de ventas agrupada por día, semana (inicia lunes) o mes en la zona horaria del negocio.
    /// Incluye los periodos sin ventas para que las gráficas no salten fechas.
    /// </summary>
    public static IReadOnlyList<SalesPeriodPoint> BuildTimeSeries(
        IEnumerable<SaleLineRecord> saleLines,
        DateOnly from,
        DateOnly to,
        ReportGranularity granularity,
        TimeZoneInfo timeZone)
    {
        var buckets = new SortedDictionary<DateOnly, PeriodAccumulator>();
        for (var period = PeriodStart(from, granularity); period <= to; period = NextPeriod(period, granularity))
        {
            buckets[period] = new PeriodAccumulator();
        }

        foreach (var line in saleLines)
        {
            var localDate = BusinessCalendar.ToLocalDate(line.SoldAtUtc, timeZone);
            if (localDate < from || localDate > to)
            {
                continue;
            }

            var key = PeriodStart(localDate, granularity);
            if (!buckets.TryGetValue(key, out var bucket))
            {
                bucket = new PeriodAccumulator();
                buckets[key] = bucket;
            }

            bucket.Add(line);
        }

        return buckets
            .Select(pair => new SalesPeriodPoint(
                pair.Key,
                ProfitCalculator.Round(pair.Value.Revenue),
                ProfitCalculator.Round(pair.Value.GrossProfit),
                pair.Value.SaleIds.Count,
                pair.Value.Units))
            .ToList();
    }

    public static IReadOnlyList<TopProductRow> TopProducts(IEnumerable<SaleLineRecord> saleLines, int limit)
    {
        var lines = saleLines as IReadOnlyCollection<SaleLineRecord> ?? saleLines.ToList();
        var totalRevenue = lines.Sum(line => line.UnitPrice * line.Quantity);

        return lines
            .GroupBy(line => line.ProductId)
            .Select(group =>
            {
                var revenue = group.Sum(line => line.UnitPrice * line.Quantity);
                var latest = group.MaxBy(line => line.SoldAtUtc)!;
                return new TopProductRow(
                    group.Key,
                    latest.ProductName,
                    latest.CategoryName,
                    group.Sum(line => line.Quantity),
                    ProfitCalculator.Round(revenue),
                    ProfitCalculator.Round(group.Sum(line => (line.UnitPrice - line.UnitCost) * line.Quantity)),
                    ProfitCalculator.Percentage(revenue, totalRevenue));
            })
            .OrderByDescending(row => row.UnitsSold)
            .ThenByDescending(row => row.Revenue)
            .ThenBy(row => row.ProductName, StringComparer.CurrentCulture)
            .Take(limit)
            .ToList();
    }

    public static IReadOnlyList<PaymentMethodBreakdown> ByPaymentMethod(IEnumerable<SaleLineRecord> saleLines)
    {
        var lines = saleLines as IReadOnlyCollection<SaleLineRecord> ?? saleLines.ToList();
        var totalRevenue = lines.Sum(line => line.UnitPrice * line.Quantity);

        return Enum.GetValues<PaymentMethod>()
            .Select(method =>
            {
                var methodLines = lines.Where(line => line.PaymentMethod == method).ToList();
                var revenue = methodLines.Sum(line => line.UnitPrice * line.Quantity);
                return new PaymentMethodBreakdown(
                    method,
                    methodLines.Select(line => line.SaleId).Distinct().Count(),
                    ProfitCalculator.Round(revenue),
                    ProfitCalculator.Percentage(revenue, totalRevenue));
            })
            .ToList();
    }

    internal static DateOnly PeriodStart(DateOnly date, ReportGranularity granularity) => granularity switch
    {
        ReportGranularity.Day => date,
        ReportGranularity.Week => date.AddDays(-(((int)date.DayOfWeek + 6) % 7)),
        ReportGranularity.Month => new DateOnly(date.Year, date.Month, 1),
        _ => throw new ArgumentOutOfRangeException(nameof(granularity), granularity, null),
    };

    private static DateOnly NextPeriod(DateOnly periodStart, ReportGranularity granularity) => granularity switch
    {
        ReportGranularity.Day => periodStart.AddDays(1),
        ReportGranularity.Week => periodStart.AddDays(7),
        ReportGranularity.Month => periodStart.AddMonths(1),
        _ => throw new ArgumentOutOfRangeException(nameof(granularity), granularity, null),
    };

    private sealed class PeriodAccumulator
    {
        public decimal Revenue { get; private set; }
        public decimal GrossProfit { get; private set; }
        public int Units { get; private set; }
        public HashSet<int> SaleIds { get; } = [];

        public void Add(SaleLineRecord line)
        {
            Revenue += line.UnitPrice * line.Quantity;
            GrossProfit += (line.UnitPrice - line.UnitCost) * line.Quantity;
            Units += line.Quantity;
            SaleIds.Add(line.SaleId);
        }
    }
}
