using System.ComponentModel.DataAnnotations;

namespace ApiAggregator.Api.Contracts;

public sealed record TokenRequest(
    [Required, StringLength(100)] string Username,
    [Required, StringLength(100)] string Password);
