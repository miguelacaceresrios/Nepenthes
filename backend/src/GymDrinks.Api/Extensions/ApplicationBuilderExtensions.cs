using GymDrinks.Api.Http;

namespace GymDrinks.Api.Extensions;

public static class ApplicationBuilderExtensions
{
    private const string OpenApiRoute = "/api/openapi/{documentName}.json";

    public static WebApplication UseApiPipeline(this WebApplication app)
    {
        if (app.Configuration.GetValue<bool>("ReverseProxy:Enabled"))
        {
            app.UseForwardedHeaders();
        }

        app.UseExceptionHandler();
        app.UseStatusCodePages();

        if (app.Configuration.GetValue("Swagger:Enabled", app.Environment.IsDevelopment()))
        {
            app.MapOpenApi(OpenApiRoute).AllowAnonymous().DisableRateLimiting();
            app.UseSwaggerUI(options =>
            {
                options.RoutePrefix = "api/docs";
                options.DocumentTitle = "GymDrinks API";
                options.SwaggerEndpoint("/api/openapi/v1.json", "GymDrinks API v1");
            });
        }

        app.UseCors(ServiceCollectionExtensions.CorsPolicyName);
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseMiddleware<PasswordChangeRequiredMiddleware>();
        app.UseAuthorization();

        return app;
    }

    public static WebApplication MapApiEndpoints(this WebApplication app)
    {
        app.MapControllers();
        app.MapHealthChecks("/api/health").AllowAnonymous().DisableRateLimiting();

        return app;
    }
}
