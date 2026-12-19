using System.Collections.Frozen;
using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Core.Aggregation;

public sealed partial class AggregationService : IAggregationService
{
    private readonly FrozenDictionary<string, IDataSource> _sources;
    private readonly IItemQueryProcessor _queryProcessor;
    private readonly AggregationOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AggregationService> _logger;

    public AggregationService(
        IEnumerable<IDataSource> sources,
        IItemQueryProcessor queryProcessor,
        IOptions<AggregationOptions> options,
        TimeProvider timeProvider,
        ILogger<AggregationService> logger)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(options);

        _sources = ToLookup(sources);
        _queryProcessor = queryProcessor ?? throw new ArgumentNullException(nameof(queryProcessor));
        _options = options.Value;
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        SourceNames = _sources.Keys.Order(StringComparer.OrdinalIgnoreCase).ToList();
        Categories = _sources.Values
            .Select(source => source.Category)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public IReadOnlyList<string> SourceNames { get; }

    public IReadOnlyList<string> Categories { get; }

    public async Task<AggregationResult> AggregateAsync(AggregationQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var selected = SelectSources(query.Sources);

        var outcomes = await Task.WhenAll(
            selected.Select(source => FetchSafelyAsync(source, query.Criteria, cancellationToken)));

        var page = _queryProcessor.Apply(outcomes.SelectMany(outcome => outcome.Items), query);

        return new AggregationResult(
            page.Items,
            page.TotalCount,
            query.Page,
            query.PageSize,
            outcomes.Select(outcome => outcome.Result).ToList());
    }

    private async Task<SourceOutcome> FetchSafelyAsync(
        IDataSource source, FetchCriteria criteria, CancellationToken cancellationToken)
    {
        var startedAt = _timeProvider.GetTimestamp();

        using var timeout = new CancellationTokenSource(_options.SourceTimeout, _timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        try
        {
            // WaitAsync so a source that ignores the token can't block the response
            var data = await source.FetchAsync(criteria, linked.Token).WaitAsync(linked.Token);

            var status = data.Freshness == DataFreshness.Stale ? SourceStatus.Stale : SourceStatus.Ok;
            var result = new SourceResult(
                source.Name,
                status,
                data.Items.Count,
                _timeProvider.GetElapsedTime(startedAt),
                FromCache: data.Freshness != DataFreshness.Live);

            return new SourceOutcome(data.Items, result);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            LogSourceTimedOut(source.Name, _options.SourceTimeout.TotalMilliseconds);
            return Failed(source, startedAt, $"Timed out after {_options.SourceTimeout.TotalMilliseconds:0} ms.");
        }
        catch (Exception exception)
        {
            LogSourceFailed(exception, source.Name);
            return Failed(source, startedAt, "The source could not be reached.");
        }
    }

    private SourceOutcome Failed(IDataSource source, long startedAt, string error) =>
        new([], new SourceResult(
            source.Name,
            SourceStatus.Failed,
            ItemCount: 0,
            _timeProvider.GetElapsedTime(startedAt),
            FromCache: false,
            error));

    private IReadOnlyCollection<IDataSource> SelectSources(IReadOnlyCollection<string> requested)
    {
        if (requested.Count == 0)
        {
            return _sources.Values;
        }

        var unknown = requested.Where(name => !_sources.ContainsKey(name)).ToList();
        if (unknown.Count > 0)
        {
            throw new ArgumentException(
                $"Unknown source(s): {string.Join(", ", unknown)}. Available: {string.Join(", ", SourceNames)}.",
                "query");
        }

        return requested.Distinct(StringComparer.OrdinalIgnoreCase).Select(name => _sources[name]).ToList();
    }

    private static FrozenDictionary<string, IDataSource> ToLookup(IEnumerable<IDataSource> sources)
    {
        var list = sources.ToList();

        var duplicates = list
            .GroupBy(source => source.Name, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();

        if (duplicates.Count > 0)
        {
            throw new InvalidOperationException(
                $"Each data source needs a unique name. Duplicates: {string.Join(", ", duplicates)}.");
        }

        return list.ToFrozenDictionary(source => source.Name, StringComparer.OrdinalIgnoreCase);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Source {Source} timed out after {TimeoutMs} ms")]
    private partial void LogSourceTimedOut(string source, double timeoutMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Source {Source} failed")]
    private partial void LogSourceFailed(Exception exception, string source);

    private sealed record SourceOutcome(IReadOnlyList<AggregatedItem> Items, SourceResult Result);
}
