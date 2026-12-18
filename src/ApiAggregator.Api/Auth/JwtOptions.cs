using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace ApiAggregator.Api.Auth;

public sealed class JwtOptions : IValidatableObject
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; set; } = "";

    [Required]
    public string Audience { get; set; } = "";

    // HMAC-SHA256 wants at least 256 bits. Outside Development it comes from
    // user-secrets or the Jwt__SigningKey environment variable.
    [Required]
    [MinLength(32)]
    public string SigningKey { get; set; } = "";

    public TimeSpan Lifetime { get; set; } = TimeSpan.FromHours(1);

    // Demo only: one user from configuration stands in for a real identity provider.
    [Required]
    public string DemoUsername { get; set; } = "";

    [Required]
    public string DemoPassword { get; set; } = "";

    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Lifetime <= TimeSpan.Zero)
        {
            yield return new ValidationResult($"{nameof(Lifetime)} must be positive.", [nameof(Lifetime)]);
        }
    }
}
