using FluentValidation;
using Nepenthes.Domain.Identity;

namespace Nepenthes.Application.Common.Validation;

public static class ValidationRules
{
    public const int PasswordMinLength = 8;
    public const int PasswordMaxLength = 64;

    public static IRuleBuilderOptions<T, string> ValidPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule
            .NotEmpty()
            .MinimumLength(PasswordMinLength)
            .MaximumLength(PasswordMaxLength)
            .Matches("[A-Za-zÁÉÍÓÚáéíóúÑñ]").WithMessage("La contraseña debe contener al menos una letra.")
            .Matches("[0-9]").WithMessage("La contraseña debe contener al menos un número.");

    public static IRuleBuilderOptions<T, string> ValidUsername<T>(this IRuleBuilder<T, string> rule) =>
        rule
            .NotEmpty()
            .Length(3, User.UsernameMaxLength)
            .Matches("^[A-Za-z0-9._-]+$").WithMessage("El usuario solo admite letras, números, punto, guion y guion bajo.");

    public static IRuleBuilderOptions<T, string> ValidReason<T>(this IRuleBuilder<T, string> rule, int minLength, int maxLength) =>
        rule
            .NotEmpty()
            .Must(reason => reason is not null && reason.Trim().Length >= minLength)
            .WithMessage($"Describe el motivo (mínimo {minLength} caracteres).")
            .MaximumLength(maxLength);
}
