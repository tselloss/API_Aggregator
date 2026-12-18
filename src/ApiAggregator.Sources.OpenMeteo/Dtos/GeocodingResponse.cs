using System.Text.Json.Serialization;

namespace ApiAggregator.Sources.OpenMeteo.Dtos;

internal sealed class GeocodingResponse
{
    // missing when the city isn't found
    [JsonPropertyName("results")]
    public IReadOnlyList<Place>? Results { get; init; }
}

internal sealed class Place
{
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    [JsonPropertyName("country")]
    public string? Country { get; init; }

    [JsonPropertyName("latitude")]
    public required double Latitude { get; init; }

    [JsonPropertyName("longitude")]
    public required double Longitude { get; init; }
}
