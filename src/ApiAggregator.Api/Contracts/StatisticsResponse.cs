namespace ApiAggregator.Api.Contracts;

public sealed record StatisticsResponse(IReadOnlyList<SourceStatisticsResponse> Sources);

public sealed record SourceStatisticsResponse(
    string Source,
    long TotalRequests,
    long FailedRequests,
    double AverageResponseMs,
    IReadOnlyList<BucketResponse> Buckets);

public sealed record BucketResponse(string Name, string Range, long Requests, double AverageResponseMs);
