using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using ApiAggregator.Core.Abstractions;
using ApiAggregator.Core.Models;
using ApiAggregator.Core.Scoring;
using ApiAggregator.Sources.OpenMeteo.Dtos;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Sources.OpenMeteo;

/// <summary>
/// Daily forecast for a city, one item per day.
/// </summary>
internal sealed class OpenMeteoDataSource(HttpClient httpClient, IOptions<OpenMeteoOptions> options) : IDataSource
{
    public const string SourceName = "openmeteo";
    public const string Category = "weather";

    private const string DailyFields =
        "weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
    };

    private readonly OpenMeteoOptions _options = options.Value;

    public string Name => SourceName;

    public async Task<SourceData> FetchAsync(FetchCriteria criteria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        var city = string.IsNullOrWhiteSpace(criteria.City) ? _options.DefaultCity : criteria.City.Trim();

        var place = await FindPlaceAsync(city, cancellationToken);
        if (place is null)
        {
            // unknown city: nothing to show, but not an error either
            return new SourceData([]);
        }

        var forecast = await httpClient.GetFromJsonAsync<ForecastResponse>(
            BuildForecastUri(place), JsonOptions, cancellationToken);

        return new SourceData(forecast is null ? [] : ToItems(place, forecast));
    }

    private async Task<Place?> FindPlaceAsync(string city, CancellationToken cancellationToken)
    {
        var uri = new Uri(
            _options.GeocodingAddress,
            $"search?name={Uri.EscapeDataString(city)}&count=1&language=en&format=json");

        var response = await httpClient.GetFromJsonAsync<GeocodingResponse>(uri, JsonOptions, cancellationToken);
        return response?.Results?.FirstOrDefault();
    }

    private Uri BuildForecastUri(Place place) =>
        // invariant culture, otherwise el-GR writes 37,98
        new(_options.ForecastAddress, string.Create(
            CultureInfo.InvariantCulture,
            $"forecast?latitude={place.Latitude}&longitude={place.Longitude}&daily={DailyFields}&timezone=auto&forecast_days={_options.ForecastDays}"));

    private static List<AggregatedItem> ToItems(Place place, ForecastResponse forecast)
    {
        var daily = forecast.Daily;
        var offset = TimeSpan.FromSeconds(forecast.UtcOffsetSeconds);
        var placeName = place.Country is null ? place.Name : $"{place.Name}, {place.Country}";

        return daily.Days
            .Select((day, i) =>
            {
                var code = daily.WeatherCodes.ElementAtOrDefault(i);
                var min = daily.MinTemperatures.ElementAtOrDefault(i);
                var max = daily.MaxTemperatures.ElementAtOrDefault(i);
                var rain = daily.PrecipitationProbabilities.ElementAtOrDefault(i);

                return new AggregatedItem
                {
                    Source = SourceName,
                    Category = Category,
                    Title = $"{placeName}: {WeatherCodes.Describe(code)}",
                    Description = Describe(min, max, rain),
                    Timestamp = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), offset),
                    Relevance = RankScore.From(i, daily.Days.Count),
                    Metadata = new Dictionary<string, string>
                    {
                        ["weatherCode"] = Format(code),
                        ["temperatureMin"] = Format(min),
                        ["temperatureMax"] = Format(max),
                        ["precipitationProbability"] = Format(rain),
                        ["latitude"] = Format(place.Latitude),
                        ["longitude"] = Format(place.Longitude),
                    },
                };
            })
            .ToList();
    }

    private static string Describe(double? min, double? max, int? rain)
    {
        var temperature = min is null || max is null
            ? "Temperature not available"
            : string.Create(CultureInfo.InvariantCulture, $"{min:0.#} to {max:0.#} °C");

        return rain is null
            ? temperature
            : string.Create(CultureInfo.InvariantCulture, $"{temperature}, {rain}% chance of rain");
    }

    private static string Format(IFormattable? value) =>
        value?.ToString(null, CultureInfo.InvariantCulture) ?? "";
}
