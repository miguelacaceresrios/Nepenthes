using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GymDrinks.Infrastructure.Persistence.Conventions;

/// <summary>
/// La base guarda fechas UTC sin zona; al leerlas se marcan como UTC para que la API las serialice con "Z".
/// Aplica también a las propiedades DateTime? (EF no invoca el conversor con nulos).
/// </summary>
internal sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc),
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
