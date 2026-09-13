using FluentValidation;
using GymDrinks.Application.Common.Validation;
using GymDrinks.Domain.Identity;

namespace GymDrinks.Application.Identity;

public sealed record LoginRequest(string Username, string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record SessionUserDto(int Id, string FullName, string Username, UserRole Role, bool MustChangePassword);

/// <summary>Resultado interno de autenticación; la API decide qué partes van en cookies y cuáles en el cuerpo.</summary>
public sealed record AuthSession(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    SessionUserDto User);

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Username).NotEmpty().MaximumLength(User.UsernameMaxLength).WithName("usuario");
        RuleFor(request => request.Password).NotEmpty().MaximumLength(ValidationRules.PasswordMaxLength).WithName("contraseña");
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(request => request.CurrentPassword).NotEmpty().WithName("contraseña actual");
        RuleFor(request => request.NewPassword)
            .ValidPassword()
            .NotEqual(request => request.CurrentPassword).WithMessage("La nueva contraseña debe ser distinta de la actual.")
            .WithName("nueva contraseña");
    }
}
