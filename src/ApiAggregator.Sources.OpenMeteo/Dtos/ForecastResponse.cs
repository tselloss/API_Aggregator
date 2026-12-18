using System.Text.Json.Serialization;

namespace ApiAggregator.Sources.OpenMeteo.Dtos;

internal sealed class ForecastResponse
{
    [JsonPropertyName("utc_offset_seconds")]
    public required int UtcOffsetSeconds { get; init; }

    [JsonPropertyName("daily")]
    public required DailyForecast Daily { get; init; }
}

// one array per field, index i is day i
internal sealed class DailyForecast
{
    [JsonPropertyName("time")]
    public required IReadOnlyList<DateOnly> Days { get; init; }

    [JsonPropertyName("weather_code")]
    public required IReadOnlyList<int?> WeatherCodes { get; init; }

    [JsonPropertyName("temperature_2m_max")]
    public required IReadOnlyList<double?> MaxTemperatures { get; init; }

    [JsonPropertyName("temperature_2m_min")]
    public required IReadOnlyList<double?> MinTemperatures { get; init; }

    [JsonPropertyName("precipitation_probability_max")]
    public required IReadOnlyList<int?> PrecipitationProbabilities { get; init; }
}
