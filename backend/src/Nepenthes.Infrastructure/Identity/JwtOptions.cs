using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Nepenthes.Infrastructure.Identity;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; set; } = "Nepenthes.Api";

    [Required]
    public string Audience { get; set; } = "Nepenthes.Web";

    /// <summary>Clave HMAC-SHA256; mínimo 32 caracteres aleatorios.</summary>
    [Required]
    [MinLength(32, ErrorMessage = "Jwt:SigningKey debe tener al menos 32 caracteres.")]
    public string SigningKey { get; set; } = string.Empty;

    [Range(1, 240)]
    public int AccessTokenMinutes { get; set; } = 15;

    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}
