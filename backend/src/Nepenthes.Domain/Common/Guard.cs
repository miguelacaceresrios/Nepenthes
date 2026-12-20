namespace Nepenthes.Domain.Common;

internal static class Guard
{
    public static string Required(string? value, string fieldName, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException("validation.required", $"El campo '{fieldName}' es obligatorio.");
        }

        return MaxLength(trimmed, fieldName, maxLength);
    }

    public static string? Optional(string? value, string fieldName, int maxLength)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : MaxLength(trimmed, fieldName, maxLength);
    }

    public static decimal NonNegative(decimal value, string fieldName) =>
        value >= 0
            ? value
            : throw new DomainException("validation.negative", $"El campo '{fieldName}' no puede ser negativo.");

    public static int NonNegative(int value, string fieldName) =>
        value >= 0
            ? value
            : throw new DomainException("validation.negative", $"El campo '{fieldName}' no puede ser negativo.");

    public static int Positive(int value, string fieldName) =>
        value > 0
            ? value
            : throw new DomainException("validation.not_positive", $"El campo '{fieldName}' debe ser mayor que cero.");

    private static string MaxLength(string value, string fieldName, int maxLength) =>
        value.Length <= maxLength
            ? value
            : throw new DomainException("validation.max_length", $"El campo '{fieldName}' admite máximo {maxLength} caracteres.");
}
