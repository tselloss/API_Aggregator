using System.ComponentModel.DataAnnotations;

namespace ApiAggregator.Api.Contracts;

public sealed record TokenRequest
{
    /// <summary>The demo user name from configuration.</summary>
    /// <example>demo</example>
    [Required]
    [StringLength(100)]
    public string Username { get; init; } = "";

    /// <summary>The demo password from configuration.</summary>
    /// <example>demo-password</example>
    [Required]
    [StringLength(100)]
    public string Password { get; init; } = "";
}
