using System.Globalization;
using ApiAggregator.Core.Models;
using ApiAggregator.Sources.OpenMeteo;
using ApiAggregator.Tests.TestSupport;

namespace ApiAggregator.Tests.Sources;

public class OpenMeteoDataSourceTests
{
    private const string Athens = """
        {
          "results": [
            { "id": 264371, "name": "Athens", "latitude": 37.98376, "longitude": 23.72784, "country": "Greece" }
          ],
          "generationtime_ms": 0.6
        }
        """;

    private const string ThreeDays = """
        {
          "latitude": 38.0,
          "longitude": 23.75,
          "utc_offset_seconds": 7200,
          "timezone": "Europe/Athens",
          "daily": {
            "time": ["2026-12-18", "2026-12-19", "2026-12-20"],
            "weather_code": [2, 61, null],
            "temperature_2m_max": [16.4, 13.0, null],
            "temperature_2m_min": [9.1, 8.0, null],
            "precipitation_probability_max": [10, 85, null]
          }
        }
        """;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task FetchAsync_returns_one_item_per_forecast_day()
    {
        // Arrange
        var network = new StubHttpMessageHandler().Respond("/search", Athens).Respond("/forecast", ThreeDays);
        var source = SourceTestHost.Create(s => s.AddOpenMeteoSource(), network);

        // Act
        var data = await source.FetchAsync(new FetchCriteria(City: "Athens"), Ct);

        // Assert
        Assert.Equal("openmeteo", source.Name);
        Assert.Equal(3, data.Items.Count);

        var today = data.Items[0];
        Assert.Equal("openmeteo", today.Source);
        Assert.Equal("weather", today.Category);
        Assert.Equal("Athens, Greece: Partly cloudy", today.Title);
        Assert.Equal("9.1 to 16.4 °C, 10% chance of rain", today.Description);
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 0, 0, 0, TimeSpan.FromHours(2)), today.Timestamp);
        Assert.Equal("Athens, Greece: Rain", data.Items[1].Title);
        Assert.Equal([1.0, 2.0 / 3, 1.0 / 3], data.Items.Select(i => i.Relevance));
    }

    [Fact]
    public async Task FetchAsync_looks_up_the_city_then_asks_for_its_forecast()
    {
        // Arrange
        var network = new StubHttpMessageHandler().Respond("/search", Athens).Respond("/forecast", ThreeDays);
        var source = SourceTestHost.Create(s => s.AddOpenMeteoSource(), network);

        // Act
        await source.FetchAsync(new FetchCriteria(City: " Thessaloniki "), Ct);

        // Assert
        Assert.Equal(2, network.Requests.Count);

        var geocoding = network.Requests[0];
        Assert.Equal("https://geocoding-api.open-meteo.com/v1/search", geocoding.RequestUri.GetLeftPart(UriPartial.Path));
        Assert.Contains("name=Thessaloniki&", geocoding.Query);

        var forecast = network.Requests[1];
        Assert.Equal("https://api.open-meteo.com/v1/forecast", forecast.RequestUri.GetLeftPart(UriPartial.Path));
        Assert.Contains("latitude=37.98376&longitude=23.72784", forecast.Query);
        Assert.Contains("forecast_days=7", forecast.Query);
    }

    [Fact]
    public async Task FetchAsync_writes_coordinates_with_a_dot_on_a_greek_machine()
    {
        // Arrange
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("el-GR");
        try
        {
            var network = new StubHttpMessageHandler().Respond("/search", Athens).Respond("/forecast", ThreeDays);
            var source = SourceTestHost.Create(s => s.AddOpenMeteoSource(), network);

            // Act
            var data = await source.FetchAsync(new FetchCriteria(City: "Athens"), Ct);

            // Assert
            Assert.Contains("latitude=37.98376&longitude=23.72784", network.Requests[1].Query);
            Assert.Equal("9.1 to 16.4 °C, 10% chance of rain", data.Items[0].Description);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public async Task FetchAsync_returns_no_items_for_an_unknown_city_without_asking_for_a_forecast()
    {
        // Arrange
        var network = new StubHttpMessageHandler().Respond("/search", """{ "generationtime_ms": 0.4 }""");
        var source = SourceTestHost.Create(s => s.AddOpenMeteoSource(), network);

        // Act
        var data = await source.FetchAsync(new FetchCriteria(City: "Atlantis"), Ct);

        // Assert
        Assert.Empty(data.Items);
        Assert.Single(network.Requests);
    }
}
