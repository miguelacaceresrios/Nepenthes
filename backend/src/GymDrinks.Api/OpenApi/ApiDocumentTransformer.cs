using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace GymDrinks.Api.OpenApi;

internal sealed class ApiDocumentTransformer : IOpenApiDocumentTransformer
{
    private const string BearerSchemeName = "Bearer";

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info = new OpenApiInfo
        {
            Title = "GymDrinks API",
            Version = "v1",
            Description =
                "API del sistema de gestión de bebidas del gimnasio. "
                + "Autenticación: el frontend usa cookies httpOnly; desde Swagger, inicia sesión con POST /api/auth/login, "
                + "copia `accessToken` y pégalo en **Authorize**. Los errores siguen el formato ProblemDetails con un `code` estable.",
        };

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[BearerSchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Token de acceso obtenido en /api/auth/login.",
        };

        document.Security =
        [
            new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerSchemeName, document)] = [],
            },
        ];

        return Task.CompletedTask;
    }
}
