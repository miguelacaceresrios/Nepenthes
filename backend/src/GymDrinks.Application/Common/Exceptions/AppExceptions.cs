namespace GymDrinks.Application.Common.Exceptions;

/// <summary>
/// Errores esperados de la capa de aplicación; la API los traduce a respuestas ProblemDetails con su código HTTP.
/// </summary>
public abstract class AppException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed class NotFoundException(string entityName, object key)
    : AppException("not_found", $"{entityName} con id '{key}' no existe.");

public sealed class ConflictException(string code, string message) : AppException(code, message);

public sealed class ForbiddenException(string code, string message) : AppException(code, message);

public sealed class UnauthorizedException(string code, string message) : AppException(code, message);
