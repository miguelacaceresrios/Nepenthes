namespace GymDrinks.Domain.Common;

/// <summary>
/// Violación de una regla de negocio. <see cref="Code"/> es estable y apto para que el cliente reaccione a él.
/// </summary>
public sealed class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
