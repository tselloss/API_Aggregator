using System.Security.Cryptography;
using System.Text;
using ApiAggregator.Api.Auth;
using ApiAggregator.Api.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Api.Controllers;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public sealed class AuthController(JwtTokenIssuer tokens, IOptions<JwtOptions> options) : ControllerBase
{
    /// <summary>
    /// Log in with the demo user and get a bearer token.
    /// </summary>
    /// <remarks>
    /// Demo only: the user comes from configuration (`demo` / `demo-password` in Development).
    /// A real setup would get its tokens from an identity provider. Paste the token under
    /// **Authorize**, or send it in an `Authorization: Bearer` header.
    /// </remarks>
    /// <response code="200">The token and when it expires.</response>
    /// <response code="400">Missing user name or password.</response>
    /// <response code="401">Wrong user name or password.</response>
    [HttpPost("token")]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    public ActionResult<TokenResponse> CreateToken(TokenRequest request)
    {
        var settings = options.Value;

        // non-short-circuit &, so both values are always compared
        if (!(Matches(request.Username, settings.DemoUsername) & Matches(request.Password, settings.DemoPassword)))
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid username or password.");
        }

        var token = tokens.Issue(request.Username);
        return new TokenResponse(token.AccessToken, "Bearer", token.ExpiresAt);
    }

    private static bool Matches(string given, string expected) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(expected));
}
