namespace ApiAggregator.Core.Models;

public sealed record SourceStatistics(
    string Source,
    long TotalRequests,
    long FailedRequests,
    double AverageMilliseconds,
    IReadOnlyList<BucketStatistics> Buckets);

public sealed record BucketStatistics(string Bucket, long Requests, double AverageMilliseconds);

public sealed record WindowStatistics(string Source, long Requests, long FailedRequests, double AverageMilliseconds);
