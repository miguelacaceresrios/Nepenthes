using FluentValidation;
using GymDrinks.Application.Common.Exceptions;
using GymDrinks.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GymDrinks.Api.Http;

internal sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    private const int SqlUniqueIndexViolation = 2601;
    private const int SqlUniqueConstraintViolation = 2627;
    private const int SqlConstraintViolation = 547;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            return true;
        }

        var problem = Map(exception);

        if (problem.Status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Error no controlado en {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }
        else if (exception is DbUpdateException)
        {
            logger.LogWarning(exception, "Restricción de base de datos violada en {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }

        await ApiProblems.WriteAsync(httpContext, problem.Status, problem.Code, problem.Title, problem.Detail, problem.Errors);
        return true;
    }

    private static MappedProblem Map(Exception exception) => exception switch
    {
        ValidationException validation => new(
            StatusCodes.Status400BadRequest,
            "validation_failed",
            "Datos inválidos",
            "Revisa los campos marcados.",
            validation.Errors
                .GroupBy(error => ApiProblems.ToCamelCasePath(error.PropertyName))
                .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).Distinct().ToArray())),
        NotFoundException notFound => new(StatusCodes.Status404NotFound, notFound.Code, "No encontrado", notFound.Message),
        UnauthorizedException unauthorized => new(StatusCodes.Status401Unauthorized, unauthorized.Code, "No autorizado", unauthorized.Message),
        ForbiddenException forbidden => new(StatusCodes.Status403Forbidden, forbidden.Code, "Acción no permitida", forbidden.Message),
        ConflictException conflict => new(StatusCodes.Status409Conflict, conflict.Code, "Conflicto", conflict.Message),
        DomainException domain => new(StatusCodes.Status409Conflict, domain.Code, "Regla de negocio", domain.Message),
        DbUpdateConcurrencyException => new(
            StatusCodes.Status409Conflict,
            "concurrency_conflict",
            "Conflicto",
            "Otro usuario modificó los mismos datos al mismo tiempo. Intenta de nuevo."),
        DbUpdateException { InnerException: SqlException { Number: SqlUniqueIndexViolation or SqlUniqueConstraintViolation } } => new(
            StatusCodes.Status409Conflict,
            "duplicate_value",
            "Valor duplicado",
            "Ya existe un registro con esos datos."),
        DbUpdateException { InnerException: SqlException { Number: SqlConstraintViolation } } => new(
            StatusCodes.Status409Conflict,
            "constraint_violation",
            "Operación no permitida",
            "La operación viola una regla de integridad de los datos."),
        BadHttpRequestException badRequest => new(badRequest.StatusCode, "bad_request", "Solicitud inválida", "La solicitud no es válida."),
        _ => new(
            StatusCodes.Status500InternalServerError,
            "internal_error",
            "Error interno",
            "Ocurrió un error inesperado. Si persiste, contacta al administrador."),
    };

    private sealed record MappedProblem(int Status, string Code, string Title, string Detail, IDictionary<string, string[]>? Errors = null);
}
