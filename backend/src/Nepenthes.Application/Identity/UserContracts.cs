using FluentValidation;
using Nepenthes.Application.Common.Paging;
using Nepenthes.Application.Common.Validation;
using Nepenthes.Domain.Identity;

namespace Nepenthes.Application.Identity;

public sealed record UserDto(
    int Id,
    string FullName,
    string Username,
    UserRole Role,
    bool IsActive,
    bool MustChangePassword,
    bool IsLockedOut,
    DateTime? LastLoginAt,
    DateTime CreatedAt);

public sealed record UserSearchQuery : PageQuery
{
    public string? Search { get; init; }
    public UserRole? Role { get; init; }
    public bool IncludeInactive { get; init; } = true;
}

public sealed record CreateUserRequest(string FullName, string Username, string Password, UserRole Role);

public sealed record UpdateUserRequest(string FullName, string Username, UserRole Role);

public sealed record ResetPasswordRequest(string NewPassword);

public sealed class UserSearchQueryValidator : PageQueryValidator<UserSearchQuery>
{
    public UserSearchQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(User.FullNameMaxLength).WithName("búsqueda");
        RuleFor(query => query.Role).IsInEnum().WithName("rol");
    }
}

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(request => request.FullName).NotEmpty().MaximumLength(User.FullNameMaxLength).WithName("nombre completo");
        RuleFor(request => request.Username).ValidUsername().WithName("usuario");
        RuleFor(request => request.Password).ValidPassword().WithName("contraseña");
        RuleFor(request => request.Role).IsInEnum().WithName("rol");
    }
}

public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(request => request.FullName).NotEmpty().MaximumLength(User.FullNameMaxLength).WithName("nombre completo");
        RuleFor(request => request.Username).ValidUsername().WithName("usuario");
        RuleFor(request => request.Role).IsInEnum().WithName("rol");
    }
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(request => request.NewPassword).ValidPassword().WithName("contraseña temporal");
    }
}
