using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace GymDrinks.Api.OpenApi;

/// <summary>
/// Documenta las respuestas de error estándar (ProblemDetails) sin repetir atributos en cada acción,
/// para que la respuesta exitosa se siga infiriendo del tipo de retorno.
/// </summary>
internal sealed class ProblemResponsesOperationTransformer : IOpenApiOperationTransformer
{
    private const string SchemaName = "ProblemDetails";
    private const string ProblemContentType = "application/problem+json";

    public async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (context.Document is not { } document)
        {
            return;
        }

        if (document.Components?.Schemas?.ContainsKey(SchemaName) != true)
        {
            var schema = await context.GetOrCreateSchemaAsync(typeof(ProblemDetails), null, cancellationToken);
            document.AddComponent(SchemaName, schema);
        }

        var description = context.Description;
        var method = description.HttpMethod?.ToUpperInvariant();
        var route = description.RelativePath ?? string.Empty;
        var allowsAnonymous = description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any();

        operation.Responses ??= new OpenApiResponses();
        AddProblem(operation, document, "400", "Datos inválidos: `errors` agrupa los mensajes por campo.");

        if (!allowsAnonymous)
        {
            AddProblem(operation, document, "401", "No autenticado o sesión expirada.");
            AddProblem(operation, document, "403", "Sin permisos para esta acción.");
        }

        if (route.Contains('{'))
        {
            AddProblem(operation, document, "404", "El recurso no existe.");
        }

        if (method is "POST" or "PUT" or "PATCH")
        {
            AddProblem(operation, document, "409", "Conflicto con una regla de negocio o con el estado actual (p. ej. stock insuficiente).");
        }

        AddProblem(operation, document, "429", "Límite de solicitudes excedido.");
    }

    private static void AddProblem(OpenApiOperation operation, OpenApiDocument document, string statusCode, string description)
    {
        if (operation.Responses!.ContainsKey(statusCode))
        {
            return;
        }

        operation.Responses[statusCode] = new OpenApiResponse
        {
            Description = description,
            Content = new Dictionary<string, OpenApiMediaType>
            {
                [ProblemContentType] = new() { Schema = new OpenApiSchemaReference(SchemaName, document) },
            },
        };
    }
}
