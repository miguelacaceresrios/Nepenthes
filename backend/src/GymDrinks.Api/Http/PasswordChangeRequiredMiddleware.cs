using GymDrinks.Infrastructure.Identity;

namespace GymDrinks.Api.Http;

/// <summary>
/// Mientras el usuario tenga una contraseña temporal solo puede usar los endpoints de autenticación.
/// </summary>
internal sealed class PasswordChangeRequiredMiddleware(RequestDelegate next)
{
    private static readonly PathString AuthPath = "/api/auth";

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.User.HasClaim(GymDrinksClaims.MustChangePassword, "true") && !context.Request.Path.StartsWithSegments(AuthPath))
        {
            await ApiProblems.WriteAsync(
                context,
                StatusCodes.Status403Forbidden,
                "auth.password_change_required",
                "Cambio de contraseña requerido",
                "Debes cambiar tu contraseña temporal antes de continuar.");
            return;
        }

        await next(context);
    }
}
