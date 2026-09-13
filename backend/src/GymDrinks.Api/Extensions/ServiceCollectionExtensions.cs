using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using GymDrinks.Api.Http;
using GymDrinks.Api.OpenApi;
using GymDrinks.Application.Common.Abstractions;
using GymDrinks.Application.Common.Options;
using GymDrinks.Domain.Identity;
using GymDrinks.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Net.Http.Headers;

namespace GymDrinks.Api.Extensions;

public static class ServiceCollectionExtensions
{
    public const string CorsPolicyName = "web-client";

    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<SalesOptions>().Bind(configuration.GetSection(SalesOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<SecurityOptions>().Bind(configuration.GetSection(SecurityOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<AuthCookieOptions>().Bind(configuration.GetSection(AuthCookieOptions.SectionName));

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();

        services
            .AddControllers(options => options.Filters.Add<FluentValidationFilter>())
            .AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions))
            .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = ApiProblems.FromModelState);
        services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));

        services.AddProblemDetails();
        services.AddExceptionHandler<ApiExceptionHandler>();

        services.AddApiAuthentication(configuration);
        services.AddApiCors(configuration);
        services.AddApiRateLimiting();
        services.AddOpenApi("v1", options =>
        {
            options.AddDocumentTransformer<ApiDocumentTransformer>();
            options.AddOperationTransformer<ProblemResponsesOperationTransformer>();
            options.AddSchemaTransformer<EnumSchemaTransformer>();
        });

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;

            // La API solo es alcanzable a través del proxy inverso dentro de la red de Docker.
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        return services;
    }

    private static void ConfigureJson(JsonSerializerOptions options)
    {
        options.Converters.Add(new JsonStringEnumConverter());
        options.NumberHandling = JsonNumberHandling.Strict;
    }

    private static void AddApiAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = jwt.CreateSigningKey(),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = GymDrinksClaims.Name,
                    RoleClaimType = GymDrinksClaims.Role,
                };

                options.Events = new JwtBearerEvents
                {
                    // El frontend usa la cookie httpOnly; Swagger y otros clientes pueden enviar el header Authorization.
                    OnMessageReceived = context =>
                    {
                        if (!context.Request.Headers.ContainsKey(HeaderNames.Authorization)
                            && context.Request.Cookies.TryGetValue(AuthCookies.AccessToken, out var token))
                        {
                            context.Token = token;
                        }

                        return Task.CompletedTask;
                    },
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        await ApiProblems.WriteAsync(
                            context.HttpContext,
                            StatusCodes.Status401Unauthorized,
                            "auth.required",
                            "No autenticado",
                            "Tu sesión no es válida o expiró. Inicia sesión de nuevo.");
                    },
                    OnForbidden = context => ApiProblems.WriteAsync(
                        context.HttpContext,
                        StatusCodes.Status403Forbidden,
                        "auth.forbidden",
                        "Acceso denegado",
                        "No tienes permisos para realizar esta acción."),
                };
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AuthorizationPolicies.AdminOnly, policy => policy.RequireRole(nameof(UserRole.Admin)));
    }

    private static void AddApiCors(this IServiceCollection services, IConfiguration configuration)
    {
        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        services.AddCors(options => options.AddPolicy(CorsPolicyName, policy =>
        {
            // Sin orígenes configurados no se permite ninguna petición cruzada (en producción todo va por el mismo dominio).
            if (allowedOrigins.Length == 0)
            {
                return;
            }

            policy
                .WithOrigins(allowedOrigins)
                .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
                .WithHeaders(HeaderNames.ContentType, HeaderNames.Authorization)
                .WithExposedHeaders(HeaderNames.ContentDisposition, HeaderNames.RetryAfter)
                .AllowCredentials();
        }));
    }

    private static void AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                await ApiProblems.WriteAsync(
                    context.HttpContext,
                    StatusCodes.Status429TooManyRequests,
                    "rate_limited",
                    "Demasiadas solicitudes",
                    "Realizaste demasiadas solicitudes en poco tiempo. Espera un momento e intenta de nuevo.");
            };

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                FixedWindow(UserOrIpKey(context), permitLimit: 600, TimeSpan.FromMinutes(1)));

            options.AddPolicy(RateLimitPolicies.Authentication, context =>
                FixedWindow(IpKey(context), permitLimit: 10, TimeSpan.FromMinutes(1)));

            options.AddPolicy(RateLimitPolicies.Session, context =>
                FixedWindow(IpKey(context), permitLimit: 60, TimeSpan.FromMinutes(1)));

            options.AddPolicy(RateLimitPolicies.Sensitive, context =>
                FixedWindow(UserOrIpKey(context), permitLimit: 30, TimeSpan.FromMinutes(1)));
        });
    }

    private static RateLimitPartition<string> FixedWindow(string key, int permitLimit, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = window,
            QueueLimit = 0,
        });

    private static string IpKey(HttpContext context) =>
        $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";

    private static string UserOrIpKey(HttpContext context) =>
        context.User.FindFirstValue(GymDrinksClaims.UserId) is { } userId ? $"user:{userId}" : IpKey(context);
}

public static class AuthorizationPolicies
{
    public const string AdminOnly = "AdminOnly";
}

public static class RateLimitPolicies
{
    public const string Authentication = "authentication";
    public const string Session = "session";
    public const string Sensitive = "sensitive";
}
