using System.Text.Json;
using System.Text.Json.Serialization;

namespace Evidentia.Common.Infrastructure.Serialization;

// The JSON contracts (packages/contracts/*.schema.json) are snake_case: "case_id", "created_at",
// enum values like "not_found". The same options are applied to HTTP (Program.cs) and to SignalR
// (RealtimeConfiguration) so both channels speak the contracts' format.
//
// Dictionary keys are NOT renamed: Error.Parameters keys must keep matching the {placeholders}
// of the error catalog templates.
public static class JsonDefaults
{
    public static void Configure(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));
    }
}
