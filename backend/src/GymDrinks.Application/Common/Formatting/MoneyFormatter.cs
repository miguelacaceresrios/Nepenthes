using System.Globalization;

namespace GymDrinks.Application.Common.Formatting;

public static class MoneyFormatter
{
    private static readonly HashSet<string> ZeroDecimalCurrencies = ["COP", "CLP", "PYG", "JPY", "KRW", "VND"];

    private static readonly Dictionary<string, string> CultureByCurrency = new(StringComparer.OrdinalIgnoreCase)
    {
        ["COP"] = "es-CO",
        ["MXN"] = "es-MX",
        ["CLP"] = "es-CL",
        ["PEN"] = "es-PE",
        ["ARS"] = "es-AR",
        ["UYU"] = "es-UY",
        ["BOB"] = "es-BO",
        ["PYG"] = "es-PY",
        ["GTQ"] = "es-GT",
        ["CRC"] = "es-CR",
        ["DOP"] = "es-DO",
        ["EUR"] = "es-ES",
        ["USD"] = "en-US",
    };

    public static int DecimalsFor(string currencyCode) =>
        ZeroDecimalCurrencies.Contains(currencyCode.ToUpperInvariant()) ? 0 : 2;

    public static CultureInfo CultureFor(string currencyCode) =>
        CultureInfo.GetCultureInfo(CultureByCurrency.GetValueOrDefault(currencyCode, "es-CO"));

    public static string Format(decimal amount, string currencyCode) =>
        amount.ToString("C" + DecimalsFor(currencyCode), CultureFor(currencyCode));
}
