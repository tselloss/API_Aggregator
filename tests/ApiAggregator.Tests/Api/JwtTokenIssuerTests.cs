using ApiAggregator.Api.Auth;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ApiAggregator.Tests.Api;

public class JwtTokenIssuerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);

    private static readonly JwtOptions Settings = new()
    {
        Issuer = "test-issuer",
        Audience = "test-audience",
        SigningKey = "a-signing-key-that-is-long-enough-for-hs256",
        Lifetime = TimeSpan.FromMinutes(30),
    };

    [Fact]
    public async Task Issues_a_signed_token_for_the_subject_that_expires_after_the_lifetime()
    {
        // Arrange
        var issuer = new JwtTokenIssuer(Options.Create(Settings), new FakeTimeProvider(Now));

        // Act
        var issued = issuer.Issue("demo");

        // Assert
        Assert.Equal(Now.AddMinutes(30), issued.ExpiresAt);

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(issued.AccessToken, new TokenValidationParameters
        {
            ValidIssuer = Settings.Issuer,
            ValidAudience = Settings.Audience,
            IssuerSigningKey = Settings.CreateSigningKey(),
            ValidateLifetime = false, // the fake clock is not the real one
        });

        Assert.True(result.IsValid, result.Exception?.Message);
        var token = (JsonWebToken)result.SecurityToken;
        Assert.Equal("demo", token.Subject);
        Assert.Equal(Now.UtcDateTime, token.ValidFrom);
        Assert.Equal(Now.AddMinutes(30).UtcDateTime, token.ValidTo);
    }
}
