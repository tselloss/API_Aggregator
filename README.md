# API Aggregator

An ASP.NET Core (.NET 10) service that calls several external APIs in parallel, merges their results into one list and returns it from a single endpoint, with filtering, sorting and paging. It keeps working when an API is slow or down, caches responses, keeps per-API request statistics in memory, and logs a warning when an API becomes unusually slow.

| Source | Name | Category | What it returns | Key needed |
|---|---|---|---|---|
| [Open-Meteo](https://open-meteo.com/) | `openmeteo` | `weather` | daily forecast for a city (one item per day) | no |
| [NewsAPI](https://newsapi.org/) | `newsapi` | `news` | articles for a keyword, or top headlines | yes, free |
| [GitHub](https://docs.github.com/en/rest/search) | `github` | `repositories` | repositories for a keyword, or the most starred C# ones | no (a token raises the rate limit) |

## Contents

1. [Running it](#running-it) (also [in Docker](#running-in-docker))
2. [Endpoints](#endpoints)
3. [Configuration](#configuration)
4. [Architecture](#architecture)
5. [Design decisions](#design-decisions)
6. [Adding a new API](#adding-a-new-api)
7. [Tests](#tests)
8. [Trade-offs and limitations](#trade-offs-and-limitations)

## Running it

You need the .NET 10 SDK (10.0.300 or later).

```bash
dotnet run --project src/ApiAggregator.Api
```

The API listens on `http://localhost:5188`. In Development, Swagger UI is at **http://localhost:5188/swagger** (`dotnet run` opens it) and the OpenAPI document is at `/openapi/v1.json`. The login body is already filled in with the demo user: run `POST /api/auth/token`, click **Authorize** and paste the token.

### API keys (optional)

Without a NewsAPI key, the `newsapi` source reports `failed` and the other two still return data. That is a quick way to see the partial-failure handling. To enable it, get a free key at newsapi.org and store it in user-secrets:

```bash
dotnet user-secrets set "Sources:NewsApi:ApiKey" "<your key>" --project src/ApiAggregator.Api
# optional: GitHub search allows 10 requests/min without a token, 30 with one
dotnet user-secrets set "Sources:GitHub:Token" "<a token with no scopes>" --project src/ApiAggregator.Api
```

### Trying it

All endpoints except the token endpoint need a bearer token. In Development the demo user is `demo` / `demo-password`.

```bash
TOKEN=$(curl -s -X POST http://localhost:5188/api/auth/token \
  -H "Content-Type: application/json" \
  -d '{"username":"demo","password":"demo-password"}' | jq -r .accessToken)

curl -H "Authorization: Bearer $TOKEN" "http://localhost:5188/api/aggregate?q=dotnet&sortBy=relevance"
curl -H "Authorization: Bearer $TOKEN" "http://localhost:5188/api/statistics"
```

[`ApiAggregator.Api.http`](src/ApiAggregator.Api/ApiAggregator.Api.http) has more sample requests for Visual Studio, Rider or the VS Code REST Client. It logs in first and reuses the token.

### Running in Docker

```bash
docker build -t api-aggregator .

# quick try with the Development settings: demo user, Swagger UI at http://localhost:8080/swagger
docker run --rm -p 8080:8080 -e ASPNETCORE_ENVIRONMENT=Development api-aggregator

# with a NewsAPI key kept in a local .env file (git-ignored), one line: Sources__NewsApi__ApiKey=<your key>
docker run --rm -p 8080:8080 -e ASPNETCORE_ENVIRONMENT=Development --env-file .env api-aggregator

# production-like: the JWT settings and API keys come from the environment
docker run --rm -p 8080:8080 \
  -e Jwt__SigningKey="<at least 32 random characters>" \
  -e Jwt__DemoUsername=demo -e Jwt__DemoPassword="<something>" \
  -e Sources__NewsApi__ApiKey="<your key>" \
  api-aggregator
```

The container listens on port 8080 and runs as a non-root user. Its `HEALTHCHECK` polls `/health`, so `docker ps` shows whether the app is answering. User-secrets don't exist inside it, so API keys are passed as environment variables.

## Endpoints

| Method | Path | Auth | Purpose |
|---|---|---|---|
| `POST` | `/api/auth/token` | none | Exchange the demo credentials for a JWT (demo only) |
| `GET` | `/api/aggregate` | Bearer | Aggregated, filtered, sorted, paged data |
| `GET` | `/api/statistics` | Bearer | Request count and average response time per API, in buckets |
| `GET` | `/health` | none | Health check for Docker or a load balancer |

Errors use [problem details](https://www.rfc-editor.org/rfc/rfc9457) (`application/problem+json`). A missing or invalid token returns `401` with no body.

### `POST /api/auth/token`

```json
{ "username": "demo", "password": "demo-password" }
```

```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "tokenType": "Bearer",
  "expiresAt": "2026-12-18T12:14:09.070873+00:00"
}
```

Wrong credentials return `401`, a missing field returns `400`. This endpoint stands in for a real identity provider; see [trade-offs](#trade-offs-and-limitations).

### `GET /api/aggregate`

| Parameter | Default | Description |
|---|---|---|
| `q` | none | Keyword, sent to the sources that support search (news, GitHub). Weather ignores it. Max 100 characters. |
| `city` | `Athens` | City for the weather forecast. The other sources ignore it. |
| `sources` | all | Source names, comma separated (`github,newsapi`) or repeated (`sources=github&sources=newsapi`). Unknown names return `400`. |
| `category` | all | Keep only one category: `weather`, `news` or `repositories`. |
| `from`, `to` | none | Keep only items with a timestamp in this range (ISO 8601). `from` must not be after `to`. |
| `sortBy` | `date` | `date` or `relevance`. |
| `order` | `desc` | `desc` or `asc`. |
| `page` | `1` | 1 to 1000. |
| `pageSize` | `20` | 1 to 100. |

Example: `GET /api/aggregate?q=dotnet&sortBy=relevance&pageSize=2` (shortened):

```json
{
  "items": [
    {
      "source": "github",
      "category": "repositories",
      "title": "microsoft/dotnet",
      "description": "This repo is the official home of .NET on GitHub...",
      "url": "https://github.com/microsoft/dotnet",
      "timestamp": "2025-09-23T22:36:40+00:00",
      "relevance": 1,
      "metadata": { "stars": "15127", "forks": "2230", "language": "HTML" }
    },
    {
      "source": "openmeteo",
      "category": "weather",
      "title": "Athens, Greece: Overcast",
      "description": "2.8 to 13.3 °C, 0% chance of rain",
      "url": null,
      "timestamp": "2026-12-18T00:00:00+02:00",
      "relevance": 1,
      "metadata": { "weatherCode": "3", "temperatureMin": "2.8", "temperatureMax": "13.3", "precipitationProbability": "0" }
    }
  ],
  "page": 1,
  "pageSize": 2,
  "totalCount": 27,
  "totalPages": 14,
  "sources": [
    { "name": "openmeteo", "status": "ok",     "itemCount": 7,  "durationMs": 513,  "fromCache": false, "error": null },
    { "name": "newsapi",   "status": "failed", "itemCount": 0,  "durationMs": 5,    "fromCache": false, "error": "The source could not be reached." },
    { "name": "github",    "status": "ok",     "itemCount": 20, "durationMs": 1132, "fromCache": false, "error": null }
  ]
}
```

Every item has the same shape whatever its source. Source-specific details go in `metadata`. `relevance` is between 0 and 1 (see [design decisions](#design-decisions)).

`sources` reports how each API did on this request:

| `status` | Meaning |
|---|---|
| `ok` | Live data, or data from the cache (`fromCache: true`). |
| `stale` | The API failed, so the last good response was returned instead. |
| `failed` | The API failed and nothing was cached. Its items are missing; the rest of the response is still `200`. |

Validation error example (`GET /api/aggregate?sources=twitter`):

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "sources": ["Unknown source(s): twitter. Available: github, newsapi, openmeteo."] }
}
```

### `GET /api/statistics`

Lists every registered API, including ones that haven't been called yet. Each HTTP call to an external API counts: retries count separately, and a weather fetch counts twice (geocoding, then forecast). Answers served from the cache don't count, because no call was made.

```json
{
  "sources": [
    {
      "source": "openmeteo",
      "totalRequests": 4,
      "failedRequests": 0,
      "averageResponseMs": 139.6,
      "buckets": [
        { "name": "fast",    "range": "< 100 ms",   "requests": 2, "averageResponseMs": 43.3 },
        { "name": "average", "range": "100-200 ms", "requests": 0, "averageResponseMs": 0 },
        { "name": "slow",    "range": "> 200 ms",   "requests": 2, "averageResponseMs": 235.9 }
      ]
    }
  ]
}
```

### `GET /health`

No token needed. It says `degraded` when more than half of an API's calls in the last 5 minutes failed, and `healthy` otherwise. Both return `200`.

It works from the statistics above rather than calling the APIs, so a load balancer polling it every few seconds doesn't eat into GitHub's 10 searches a minute. It never says `unhealthy`: with one API down the service still answers, and restarting it wouldn't fix someone else's API.

```json
{
  "status": "degraded",
  "checks": [
    {
      "name": "external-apis",
      "status": "degraded",
      "description": "Most calls failed in the last 00:05:00: github.",
      "data": {
        "github": { "status": "failing", "requests": 3, "failedRequests": 3 }
      }
    }
  ]
}
```

## Configuration

Settings are in [`appsettings.json`](src/ApiAggregator.Api/appsettings.json). Each can be overridden with user-secrets or environment variables (`Section__Key`, e.g. `Caching__FreshFor=00:01:00`). Every section is validated at startup, so a bad value stops the app with a clear message instead of failing later.

| Section | Key | Default | Meaning |
|---|---|---|---|
| `Jwt` | `Issuer`, `Audience` | `ApiAggregator` | Token issuer and audience. |
| | `SigningKey` | Development only | HMAC key, at least 32 characters. **Required outside Development.** |
| | `Lifetime` | `01:00:00` | How long a token is valid. |
| | `DemoUsername`, `DemoPassword` | Development only | The demo user. **Required outside Development.** |
| `Aggregation` | `SourceTimeout` | `00:00:10` | Longest wait for one source, retries included. |
| `Resilience` | `MaxRetries` | `2` | Retries per call (exponential backoff with jitter). |
| | `RetryDelay` | `00:00:00.300` | First retry delay. |
| | `AttemptTimeout` | `00:00:03` | Timeout of a single attempt. |
| | `TotalTimeout` | `00:00:08` | Timeout of all attempts together. Keep it below `SourceTimeout`, so the cache fallback still has time to run. |
| `Caching` | `FreshFor` | `00:05:00` | How long a response is reused before the API is called again. |
| | `KeepLastGoodFor` | `06:00:00` | How long the last good response is kept as a fallback. |
| `Statistics` | `FastBelowMs`, `SlowAboveMs` | `100`, `200` | Bucket limits. |
| | `SampleRetention` | `00:15:00` | How long single timings are kept for time-window queries. Totals are kept forever. |
| `AnomalyDetection` | `Interval` | `00:01:00` | How often the check runs. |
| | `Window` | `00:05:00` | The recent period compared with the overall average. At most `SampleRetention`. |
| | `ThresholdPercent` | `50` | Warn when the recent average is more than this much higher than the overall average. |
| | `MinimumSamples` | `5` | Calls needed in the window before a warning. |
| `HealthChecks` | `Window` | `00:05:00` | The recent period `/health` looks at. At most `SampleRetention`. |
| | `FailureThresholdPercent` | `50` | An API counts as failing when more than this share of its calls in the window failed. |
| `Sources:OpenMeteo` | `DefaultCity`, `ForecastDays` | `Athens`, `7` | |
| `Sources:NewsApi` | `ApiKey` | none | Keep in user-secrets. |
| | `Country`, `Language`, `MaxResults` | `us`, `en`, `20` | Headlines country when there's no keyword; search language; items per call. |
| `Sources:GitHub` | `Token` | none | Optional. Keep in user-secrets. |
| | `DefaultQuery`, `MaxResults` | `language:csharp`, `20` | Search used when there's no keyword; items per call. |

Outside Development, the JWT settings could come from environment variables. `--no-launch-profile` is needed because the launch profile sets Development; the app then listens on `http://localhost:5000`, and Swagger UI is off.

```bash
ASPNETCORE_ENVIRONMENT=Production \
Jwt__SigningKey="<at least 32 random characters>" Jwt__DemoUsername=demo Jwt__DemoPassword="<something>" \
  dotnet run --project src/ApiAggregator.Api --no-launch-profile
```

## Architecture

```
src/
  ApiAggregator.Core               models, abstractions, aggregation, filtering/sorting/paging (no HTTP)
  ApiAggregator.Infrastructure     resilience, caching + fallback, statistics, anomaly detector, health check
  ApiAggregator.Sources.OpenMeteo  one project per external API: typed HttpClient, DTOs, mapping
  ApiAggregator.Sources.NewsApi
  ApiAggregator.Sources.GitHub
  ApiAggregator.Api                controllers, request/response contracts, JWT, OpenAPI, composition root
tests/
  ApiAggregator.Tests
```

Core depends on nothing else. The source projects depend only on Core. Infrastructure depends on Core. The Api project wires everything together.

### How a request flows

```mermaid
flowchart LR
    Client -->|GET /api/aggregate| Controller[AggregationController]
    Controller --> Service[AggregationService]
    Service -->|in parallel, each with a timeout| C1[CachedDataSource]
    Service --> C2[CachedDataSource]
    Service --> C3[CachedDataSource]
    C1 --> S1[OpenMeteoDataSource]
    C2 --> S2[NewsApiDataSource]
    C3 --> S3[GitHubDataSource]
    S1 & S2 & S3 --> Pipe["HttpClient pipeline:<br/>retry · circuit breaker · timeouts<br/>→ StatisticsHandler (times each attempt)"]
    Pipe --> APIs[(External APIs)]
    Service --> Query[ItemQueryProcessor<br/>filter · sort · page]
    Store[(InMemoryRequestStatisticsStore)]
    Pipe -.records.-> Store
    Stats[StatisticsController] -.reads.-> Store
    Detector[PerformanceAnomalyDetector<br/>background service] -.reads.-> Store
    Health["/health<br/>ExternalApisHealthCheck"] -.reads.-> Store
```

1. The controller validates the query and calls `AggregationService`.
2. `AggregationService` starts all selected sources at once (`Task.WhenAll`). Each gets its own timeout linked to the client's cancellation token. A source that throws or times out becomes a `failed` entry in `sources`; it doesn't fail the request. If the client disconnects, everything is cancelled.
3. Each source is wrapped in `CachedDataSource`:
   - A fresh cached answer is returned without calling the API.
   - Concurrent requests for the same data share one call (HybridCache stampede protection).
   - If the call fails, the last good answer is returned and marked `stale`.
4. Inside, the typed `HttpClient` has the standard resilience handler (retries with backoff, circuit breaker, attempt and total timeouts). Inside that, `StatisticsHandler` times every attempt.
5. The merged items go through `ItemQueryProcessor` (filter, then sort, then page) and come back with the per-source status.

### Failure handling, in order

| What goes wrong | What happens | What the client sees |
|---|---|---|
| A call fails once (5xx, 408, 429, network error, attempt timeout) | Retried with exponential backoff and jitter | Nothing, if a retry succeeds |
| The API keeps failing | The circuit breaker opens and calls fail fast for a while | The fallback below |
| All attempts fail | The last good response is returned, if there is one within `KeepLastGoodFor` | `status: "stale"`, items included |
| Nothing cached either | The source is skipped | `status: "failed"`, `error` set, other sources still returned |
| The source hangs past `SourceTimeout` | Abandoned, even if it ignores the cancellation token | `failed` with "Timed out after ... ms" |
| An unexpected exception in our own code | Logged, generic problem details returned | `500` without internal details |

## Design decisions

**One `IDataSource` interface per external API.** A source only knows how to call its API and map the response to `AggregatedItem`. Retries, caching, fallback and statistics are added around it, so every source gets them the same way and none repeats them.

**Common item shape.** Every item has the same fields (`source`, `category`, `title`, `description`, `url`, `timestamp`, `relevance`). Anything else goes in `metadata`, so filtering and sorting work across all APIs.

**Relevance.** Stars, news ranking and weather can't be compared directly. Every search API already returns its results ordered by relevance, so an item's relevance comes from its position in its own source's list: first = 1, last = 1/n (`RankScore`). For weather, the sooner the day, the more relevant.

**Cache before filtering.** The cache key is the source plus the normalised keyword and city. Filtering, sorting and paging happen after the cache, so another page, sort order or date range reuses the same API call.

**Thread-safe statistics.** `InMemoryRequestStatisticsStore` keeps one counter object per source in a `ConcurrentDictionary`. Each has its own lock, because a count and its total time must change together; with separate `Interlocked` operations a reader could see the new count with the old total. Single timings for the time-window queries are kept in a queue bounded by age (`SampleRetention`) and size, so memory doesn't grow without limit.

**Anomaly detection.** `PerformanceAnomalyDetector` is a `BackgroundService` with a `PeriodicTimer` on the injected `TimeProvider`. Every `Interval` it compares each API's average over the last `Window` with its overall average. It logs a warning when the recent average is more than `ThresholdPercent` higher, but only if the window has at least `MinimumSamples` calls, so a single slow request is not reported. Example:

```
warn: github is slowing down: 151 ms average over the last 00:05:00, 100 ms overall (51% higher)
```

**JWT.** Tokens are signed with HMAC-SHA256, and issuer, audience, lifetime and algorithm are validated. The Development signing key and demo user are in `appsettings.Development.json` so the project runs straight after cloning; any other environment must set them. Demo credentials are compared in constant time.

**Time is injected.** Everything time-related uses `TimeProvider`, so tests use `FakeTimeProvider` instead of sleeping.

### SOLID

- **Single responsibility:** a source maps one API; `CachedDataSource` caches; `StatisticsHandler` measures; `ItemQueryProcessor` filters and sorts; `AggregationService` only coordinates.
- **Open/closed:** a new API is a new project plus one line in `Program.cs`. Nothing in Core, Infrastructure or the other sources changes.
- **Liskov substitution:** `CachedDataSource` is itself an `IDataSource` (a decorator), so the aggregator can't tell whether a source is cached.
- **Interface segregation:** statistics are written through `IRequestStatisticsRecorder` and read through `IRequestStatisticsReader`; the HTTP handler can't read and the controller can't write.
- **Dependency inversion:** Core defines the abstractions (`IDataSource`, `IAggregationService`, the statistics interfaces) and the other projects implement them. The Api project is the only place that knows the concrete types.

## Adding a new API

Take the [Spotify Web API](https://developer.spotify.com/documentation/web-api) as an example: it is one of the sample APIs in the assignment, but it is **not part of this project**. The steps below show what adding it would take.

1. Create a project `src/ApiAggregator.Sources.Spotify` that references `ApiAggregator.Core`.
2. Add its settings. Spotify needs an app's client ID and secret (created in the Spotify developer dashboard); keep them in user-secrets as `Sources:Spotify:ClientId` and `Sources:Spotify:ClientSecret`.

   ```csharp
   internal sealed class SpotifyOptions
   {
       public const string SectionName = "Sources:Spotify";

       public string? ClientId { get; set; }

       public string? ClientSecret { get; set; }

       // search needs a query, so this is used when the request has no keyword
       public string DefaultQuery { get; set; } = "genre:rock";
   }
   ```

3. Implement `IDataSource`. Call the API and map each result to `AggregatedItem`. Just throw on errors; the wrapper handles them.

   ```csharp
   internal sealed class SpotifyDataSource(HttpClient httpClient, IOptions<SpotifyOptions> options) : IDataSource
   {
       public const string SourceName = "spotify";
       public const string CategoryName = "music";

       public string Name => SourceName;

       public string Category => CategoryName;

       public async Task<SourceData> FetchAsync(FetchCriteria criteria, CancellationToken cancellationToken)
       {
           var query = string.IsNullOrWhiteSpace(criteria.Keyword) ? options.Value.DefaultQuery : criteria.Keyword.Trim();
           var response = await httpClient.GetFromJsonAsync<SearchResponse>(
               $"search?type=track&limit=10&q={Uri.EscapeDataString(query)}", cancellationToken);

           var tracks = response?.Tracks.Items ?? [];
           return new SourceData(tracks.Select((track, index) => new AggregatedItem
           {
               Source = SourceName,
               Category = CategoryName,
               Title = $"{track.Name} by {string.Join(", ", track.Artists.Select(artist => artist.Name))}",
               Url = track.ExternalUrls.Spotify,
               Timestamp = ReleaseDate(track.Album), // Spotify gives "2024", "2024-05" or "2024-05-17"
               Relevance = RankScore.From(index, tracks.Count),
               Metadata = new Dictionary<string, string> { ["album"] = track.Album.Name },
           }).ToList());
       }
   }
   ```

   `SearchResponse` and the other DTOs are small records for the parts of the JSON that are used, as in the existing sources.

4. Add a registration extension that binds the options and configures the typed client. Spotify is the first source here that needs an OAuth token: every call must send `Authorization: Bearer <token>`, where the token comes from Spotify's client-credentials flow (`POST https://accounts.spotify.com/api/token` with the client ID and secret) and is valid for an hour. A small `DelegatingHandler` (not shown) gets the token, keeps it until it expires and adds the header, so the data source itself doesn't deal with authentication.

   ```csharp
   public static IHttpClientBuilder AddSpotifySource(this IServiceCollection services)
   {
       services.AddOptions<SpotifyOptions>().BindConfiguration(SpotifyOptions.SectionName);
       services.AddTransient<SpotifyTokenHandler>();

       return services
           .AddDataSourceClient<SpotifyDataSource>(SpotifyDataSource.SourceName,
               (_, client) => client.BaseAddress = new Uri("https://api.spotify.com/v1/"))
           .AddHttpMessageHandler<SpotifyTokenHandler>();
   }
   ```

5. Add one line to `Program.cs`:

   ```csharp
   builder.Services.AddSpotifySource().AsAggregatedSource();
   ```

`AsAggregatedSource()` adds the resilience pipeline, the statistics handler and the cache with fallback. The new source appears in `/api/aggregate`, in `sources=` validation and in `/api/statistics` automatically.

## Tests

```bash
dotnet test                                          # everything
dotnet test -- --filter-class "*CachedDataSourceTests"   # one class
dotnet test -- --filter-method "*stale*"              # by name
```

The tests use xUnit v3 on Microsoft.Testing.Platform, FakeItEasy, `FakeTimeProvider` and `FakeLogger`. None of them calls a real API. Each one is laid out as Arrange / Act / Assert, with a comment above each part.

| Area | What is covered |
|---|---|
| Sources | Request URLs and headers, mapping and ranking, error cases (no key, error status, unknown city), culture-independent formatting, all against a stubbed `HttpMessageHandler` |
| Aggregation | Sources called at the same time, a failing or slow source not breaking the response, timeouts, client cancellation, unknown sources |
| Query | Category and date filters, both sort fields, paging and total count |
| Caching | Cache hit, one call for concurrent requests, stale fallback, rethrow when there is nothing to fall back to |
| Statistics | Buckets, averages, time windows with failures, many threads writing at once, timing of successful and failed calls |
| Wiring | The real HTTP pipeline: every retry attempt counted, cached answers not counted, the aggregator going through the cache |
| API | Endpoints through `WebApplicationFactory`: aggregated response, validation `400`, both forms of `sources`, statistics shape, `401` without a valid token, `/health` without a token, the allowed values in the OpenAPI document |
| Auth, anomalies, health | Token signature, claims and expiry; anomaly warning, threshold edge case, too few samples; health degraded by a failing API, healthy at the threshold |

## Trade-offs and limitations

- **In-memory state.** The cache, the last-good fallback and the statistics live in one process. They are lost on restart and not shared between instances. To scale out, HybridCache can take a Redis second-level cache just by registering one, the last-good copies could move to the same store, and the statistics would move to a shared store or to OpenTelemetry metrics.
- **Fetch, then filter.** Each API returns up to `MaxResults` items (20). Filtering and paging happen on that merged set, so `totalCount` counts what was fetched, not everything each API has. Paging through all results of three different APIs consistently isn't possible without cursors per source, which would make the response much more complex.
- **Relevance is by position.** It's comparable between sources only roughly: the first result of each source is 1.
- **Demo authentication.** One configured user and a symmetric key are enough to show bearer validation. A real deployment would get tokens from an identity provider (Entra ID, Auth0, Keycloak) with asymmetric keys, and the token endpoint would go.
- **The overall average includes the recent window.** This makes the anomaly check slightly cautious: a slowdown has to be clear to show up. Comparing only with older calls would be more sensitive, but the older timings are not kept per call.
- **Statistics count attempts.** Retries count separately, because each is a real call with a real response time. The share of client requests that failed shows in the `sources` status instead.
- **Rate limits.** GitHub search allows 10 requests a minute without a token; NewsAPI's free plan has a daily limit. The 5-minute cache keeps normal use well below both.
