using System.Collections.Concurrent;
using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.Models;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Infrastructure.Statistics;

public sealed class InMemoryRequestStatisticsStore(IOptions<StatisticsOptions> options, TimeProvider timeProvider)
    : IRequestStatisticsRecorder, IRequestStatisticsReader
{
    private const int Fast = 0;
    private const int Average = 1;
    private const int Slow = 2;
    private static readonly string[] BucketNames = ["fast", "average", "slow"];

    private readonly ConcurrentDictionary<string, SourceCounters> _sources = new(StringComparer.OrdinalIgnoreCase);
    private readonly StatisticsOptions _options = options.Value;

    public void Record(string source, TimeSpan duration, bool succeeded)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        var counters = _sources.GetOrAdd(source, _ => new SourceCounters());
        counters.Add(BucketOf(duration), duration.TotalMilliseconds, succeeded, timeProvider.GetUtcNow(), _options);
    }

    public IReadOnlyList<SourceStatistics> GetAll() =>
        _sources
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Select(pair => pair.Value.Snapshot(pair.Key)).ToList();

    public IReadOnlyList<WindowStatistics> GetSince(DateTimeOffset since) =>
        _sources
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Select(pair => pair.Value.Since(pair.Key, since)).ToList();

    private int BucketOf(TimeSpan duration)
    {
        var ms = duration.TotalMilliseconds;

        if (ms < _options.FastBelowMs)
        {
            return Fast;
        }

        return ms > _options.SlowAboveMs ? Slow : Average;
    }

    // One lock per source rather than Interlocked: a request count and its total time have to
    // change together, otherwise a reader could see the new count with the old total.
    private sealed class SourceCounters
    {
        private readonly Lock _lock = new();
        private readonly long[] _requests = new long[BucketNames.Length];
        private readonly double[] _totalMs = new double[BucketNames.Length];
        private readonly Queue<(DateTimeOffset At, double Ms, bool Succeeded)> _samples = new();
        private long _failed;

        public void Add(int bucket, double ms, bool succeeded, DateTimeOffset now, StatisticsOptions options)
        {
            lock (_lock)
            {
                _requests[bucket]++;
                _totalMs[bucket] += ms;

                if (!succeeded)
                {
                    _failed++;
                }

                _samples.Enqueue((now, ms, succeeded));

                var cutoff = now - options.SampleRetention;
                while (_samples.Count > 0
                    && (_samples.Peek().At < cutoff || _samples.Count > options.MaxSamplesPerSource))
                {
                    _samples.Dequeue();
                }
            }
        }

        public SourceStatistics Snapshot(string source)
        {
            lock (_lock)
            {
                var buckets = BucketNames
                    .Select((name, i) => new BucketStatistics(name, _requests[i], AverageOf(_totalMs[i], _requests[i])))
                    .ToList();

                var total = _requests.Sum();
                return new SourceStatistics(source, total, _failed, AverageOf(_totalMs.Sum(), total), buckets);
            }
        }

        public WindowStatistics Since(string source, DateTimeOffset since)
        {
            lock (_lock)
            {
                var count = 0L;
                var failed = 0L;
                var totalMs = 0.0;

                foreach (var (at, ms, succeeded) in _samples)
                {
                    if (at >= since)
                    {
                        count++;
                        totalMs += ms;

                        if (!succeeded)
                        {
                            failed++;
                        }
                    }
                }

                return new WindowStatistics(source, count, failed, AverageOf(totalMs, count));
            }
        }

        private static double AverageOf(double totalMs, long count) => count == 0 ? 0 : totalMs / count;
    }
}
