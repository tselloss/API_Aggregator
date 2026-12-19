using System.Text.Json;

namespace ApiAggregator.Core.Http;

/// <summary>
/// JSON settings for the external APIs' responses. `required` makes a missing field throw and
/// RespectNullableAnnotations makes a null in a non-nullable field throw, so a changed API
/// shows up as a failed source, not half-empty items.
/// </summary>
public static class SourceJson
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            RespectNullableAnnotations = true,
        };

        // shared by all sources, so lock it
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
