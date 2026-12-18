namespace ApiAggregator.Api.Contracts;

public sealed record TokenResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAt);
