using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Nepenthes.Api.Http;

/// <summary>
/// Formato único de error de la API: ProblemDetails (RFC 9457) con <c>code</c> estable, <c>traceId</c>
/// y, en errores de validación, <c>errors</c> agrupados por campo.
/// </summary>
public static class ApiProblems
{
    public static Task WriteAsync(
        HttpContext httpContext,
        int status,
        string code,
        string title,
        string detail,
        IDictionary<string, string[]>? errors = null)
    {
        var problem = Create(httpContext, status, code, title, detail, errors);
        httpContext.Response.StatusCode = status;

        var problemDetailsService = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        return problemDetailsService.WriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem }).AsTask();
    }

    public static ObjectResult ToResult(HttpContext httpContext, int status, string code, string title, string detail) =>
        new(Create(httpContext, status, code, title, detail, errors: null))
        {
            StatusCode = status,
            ContentTypes = { "application/problem+json" },
        };

    public static IActionResult FromModelState(ActionContext context)
    {
        var errors = context.ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .ToDictionary(
                entry => ToCamelCasePath(entry.Key),
                entry => entry.Value!.Errors
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage) ? "Valor no válido." : error.ErrorMessage)
                    .ToArray());

        var problem = Create(
            context.HttpContext,
            StatusCodes.Status400BadRequest,
            "validation_failed",
            "Datos inválidos",
            "La solicitud tiene un formato no válido.",
            errors);

        return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
    }

    public static string ToCamelCasePath(string path) =>
        string.Join('.', path.Split('.').Select(segment => segment.Length == 0 ? segment : char.ToLowerInvariant(segment[0]) + segment[1..]));

    private static ProblemDetails Create(
        HttpContext httpContext,
        int status,
        string code,
        string title,
        string detail,
        IDictionary<string, string[]>? errors)
    {
        ProblemDetails problem = errors is null ? new ProblemDetails() : new HttpValidationProblemDetails(errors);
        problem.Status = status;
        problem.Title = title;
        problem.Detail = detail;
        problem.Type = $"https://httpstatuses.io/{status}";
        problem.Instance = httpContext.Request.Path;
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        return problem;
    }
}
