using System.Text.Json;
using System.Text.Json.Serialization;

namespace Evidentia.Modules.Analyses.Application.Abstractions.Data;

// How the findings, contradictions, timeline and gaps of an analysis are stored (jsonb columns):
// the contract's shape, snake_case with enum values as strings. EF writes it
// (AnalysisConfiguration) and the Dapper queries read it back.
public static class AnalysisJson
{
    public static readonly JsonSerializerOptions Options = CreateOptions();

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, Options)
        ?? throw new InvalidOperationException($"Stored analysis JSON is null for {typeof(T).Name}.");

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false) },
        };
        options.MakeReadOnly(populateMissingResolver: true);

        return options;
    }
}
