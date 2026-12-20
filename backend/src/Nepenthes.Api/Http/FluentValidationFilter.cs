using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Nepenthes.Api.Http;

/// <summary>
/// Valida con FluentValidation cada argumento de acción que tenga un validador registrado.
/// Los errores se propagan como <see cref="ValidationException"/> y los traduce <see cref="ApiExceptionHandler"/>.
/// </summary>
internal sealed class FluentValidationFilter(IServiceProvider serviceProvider) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
            {
                continue;
            }

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (serviceProvider.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            if (!result.IsValid)
            {
                throw new ValidationException(result.Errors);
            }
        }

        await next();
    }
}
