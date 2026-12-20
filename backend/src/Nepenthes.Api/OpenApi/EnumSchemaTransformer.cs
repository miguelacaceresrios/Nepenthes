using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Nepenthes.Api.OpenApi;

/// <summary>
/// Los enums usados como filtros opcionales generan un esquema compartido con <c>null</c> entre sus valores.
/// La opcionalidad ya se expresa en cada parámetro o propiedad, así que se deja el enum limpio.
/// </summary>
internal sealed class EnumSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        if (schema.Enum is { Count: > 0 } values && values.Any(value => value is null))
        {
            schema.Enum = values.Where(value => value is not null).ToList();
        }

        return Task.CompletedTask;
    }
}
