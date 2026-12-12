using System.Text;
using Microsoft.AspNetCore.Http;

namespace Evidentia.Common.Infrastructure.Logging;

// Reads the request body for error logging without consuming it for the rest of the pipeline.
// Requires HttpRequest.EnableBuffering() earlier in the pipeline (see Program.cs). Only JSON
// bodies are read: an evidence upload (multipart, possibly many MB) is never loaded into a log.
public static class RequestBodyReader
{
    public static async Task<string> ReadRedactedAsync(HttpRequest request)
    {
        if (!request.Body.CanSeek || !IsJson(request.ContentType))
        {
            return string.Empty;
        }

        long originalPosition = request.Body.Position;
        request.Body.Position = 0;

        using var reader = new StreamReader(request.Body, Encoding.UTF8, leaveOpen: true);
        string raw = await reader.ReadToEndAsync();

        request.Body.Position = originalPosition;

        return RequestBodyRedactor.Redact(raw);
    }

    private static bool IsJson(string? contentType) =>
        contentType is not null && contentType.Contains("json", StringComparison.OrdinalIgnoreCase);
}
