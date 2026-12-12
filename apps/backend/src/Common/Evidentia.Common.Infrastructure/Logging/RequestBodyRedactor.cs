using System.Text;
using System.Text.Json;

namespace Evidentia.Common.Infrastructure.Logging;

// Used only on error-logging paths (GlobalExceptionHandler, Sender's failure log), so parsing
// and redacting is only paid when something failed.
public static class RequestBodyRedactor
{
    private const int MaxLength = 4096;

    private static readonly string[] SensitiveKeyFragments =
    [
        "password", "token", "secret", "apikey", "api_key", "authorization", "privatekey", "private_key"
    ];

    public static string Redact(string? rawBody)
    {
        if (string.IsNullOrWhiteSpace(rawBody))
        {
            return string.Empty;
        }

        string result = TryRedactJson(rawBody, out string? redacted) ? redacted! : rawBody;

        return result.Length > MaxLength ? string.Concat(result.AsSpan(0, MaxLength), "...(truncated)") : result;
    }

    private static bool TryRedactJson(string rawBody, out string? redacted)
    {
        try
        {
            using var document = JsonDocument.Parse(rawBody);
            using var stream = new MemoryStream();

            using (var writer = new Utf8JsonWriter(stream))
            {
                WriteRedacted(document.RootElement, writer);
            }

            redacted = Encoding.UTF8.GetString(stream.ToArray());
            return true;
        }
        catch (JsonException)
        {
            redacted = null;
            return false;
        }
    }

    private static void WriteRedacted(JsonElement element, Utf8JsonWriter writer)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();

                foreach (JsonProperty property in element.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);

                    if (IsSensitive(property.Name))
                    {
                        writer.WriteStringValue("***");
                    }
                    else
                    {
                        WriteRedacted(property.Value, writer);
                    }
                }

                writer.WriteEndObject();
                break;

            case JsonValueKind.Array:
                writer.WriteStartArray();

                foreach (JsonElement item in element.EnumerateArray())
                {
                    WriteRedacted(item, writer);
                }

                writer.WriteEndArray();
                break;

            default:
                element.WriteTo(writer);
                break;
        }
    }

    private static bool IsSensitive(string propertyName) =>
        SensitiveKeyFragments.Any(fragment => propertyName.Contains(fragment, StringComparison.OrdinalIgnoreCase));
}
