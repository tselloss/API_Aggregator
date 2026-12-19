using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace ApiAggregator.Api.OpenApi;

/// <summary>
/// Title, description and tag texts shown at the top of Swagger UI.
/// </summary>
internal sealed class DocumentInfoTransformer : IOpenApiDocumentTransformer
{
    private static readonly Dictionary<string, string> TagDescriptions = new(StringComparer.Ordinal)
    {
        ["Auth"] = "Get a token for the other endpoints.",
        ["Aggregation"] = "Data from all the external APIs in one response.",
        ["Statistics"] = "How the external APIs have been performing.",
        ["Health"] = "Whether the service and the external APIs are working.",
    };

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info = new OpenApiInfo
        {
            Title = "API Aggregator",
            Version = "v1",
            Description = """
                Fetches weather (Open-Meteo), news (NewsAPI) and GitHub repositories in parallel and
                returns them as one list you can filter, sort and page.

                **How to call the protected endpoints**
                1. `POST /api/auth/token` with the demo user (`demo` / `demo-password` in Development).
                2. Copy `accessToken` from the response.
                3. Click **Authorize**, paste the token and confirm. It is valid for one hour.
                """,
        };

        // Swagger UI shows the groups in this order: log in first
        document.Tags = new HashSet<OpenApiTag>(TagDescriptions.Select(pair =>
            new OpenApiTag { Name = pair.Key, Description = pair.Value }));

        return Task.CompletedTask;
    }
}
