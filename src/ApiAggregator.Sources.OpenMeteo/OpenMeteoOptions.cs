using System.ComponentModel.DataAnnotations;

namespace ApiAggregator.Sources.OpenMeteo;

internal sealed class OpenMeteoOptions
{
    public const string SectionName = "Sources:OpenMeteo";

    [Required]
    public Uri GeocodingAddress { get; set; } = new("https://geocoding-api.open-meteo.com/v1/");

    [Required]
    public Uri ForecastAddress { get; set; } = new("https://api.open-meteo.com/v1/");

    [Required]
    public string DefaultCity { get; set; } = "Athens";

    [Range(1, 16)]
    public int ForecastDays { get; set; } = 7;
}
