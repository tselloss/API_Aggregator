using System.Net;
using System.Text;

namespace ApiAggregator.Tests.TestSupport;

/// <summary>
/// Fake network: returns canned responses by URL and records the requests.
/// </summary>
internal sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly List<(string UrlPart, HttpStatusCode Status, string Body)> _routes = [];

    public List<RecordedRequest> Requests { get; } = [];

    public StubHttpMessageHandler Respond(string urlPart, string json, HttpStatusCode status = HttpStatusCode.OK)
    {
        _routes.Add((urlPart, status, json));
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri!.ToString();

        Requests.Add(new RecordedRequest(
            request.RequestUri,
            request.Headers.ToDictionary(header => header.Key, header => string.Join(", ", header.Value))));

        var route = _routes.FirstOrDefault(r => url.Contains(r.UrlPart, StringComparison.Ordinal));
        if (route.UrlPart is null)
        {
            throw new InvalidOperationException($"No stubbed response for {url}");
        }

        return Task.FromResult(new HttpResponseMessage(route.Status)
        {
            Content = new StringContent(route.Body, Encoding.UTF8, "application/json"),
        });
    }
}

internal sealed record RecordedRequest(Uri RequestUri, IReadOnlyDictionary<string, string> Headers)
{
    public string Query => Uri.UnescapeDataString(RequestUri.Query);
}
