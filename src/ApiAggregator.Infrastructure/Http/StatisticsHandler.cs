using ApiAggregator.Core.Abstractions;

namespace ApiAggregator.Infrastructure.Http;

/// <summary>
/// Times every call that goes out to an external API and records it for the statistics endpoint.
/// </summary>
internal sealed class StatisticsHandler(string source, IRequestStatisticsRecorder recorder, TimeProvider timeProvider)
    : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var startedAt = timeProvider.GetTimestamp();
        var succeeded = false;

        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            succeeded = response.IsSuccessStatusCode;
            return response;
        }
        finally
        {
            recorder.Record(source, timeProvider.GetElapsedTime(startedAt), succeeded);
        }
    }
}
