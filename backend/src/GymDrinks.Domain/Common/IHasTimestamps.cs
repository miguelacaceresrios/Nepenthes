namespace GymDrinks.Domain.Common;

/// <summary>
/// Entidades cuyas fechas de creación y modificación las asigna la persistencia al guardar.
/// </summary>
public interface IHasTimestamps
{
    DateTime CreatedAt { get; }
    DateTime UpdatedAt { get; }
}
