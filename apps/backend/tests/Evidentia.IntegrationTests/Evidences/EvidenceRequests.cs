using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Evidentia.IntegrationTests.Infrastructure;

namespace Evidentia.IntegrationTests.Evidences;

// HTTP helpers shared by the evidence tests.
internal static class EvidenceRequests
{
    // A minimal file that passes the PDF signature check; the text makes each one unique.
    public static byte[] Pdf(string text) => Encoding.ASCII.GetBytes($"%PDF-1.7\n% {text}\n%%EOF\n");

    public static async Task<Guid> CreateCaseAsync(TestSession owner)
    {
        HttpResponseMessage response = await owner.Client.PostAsJsonAsync("/api/cases", new { title = "Motorbike warranty" });
        response.EnsureSuccessStatusCode();

        return await ReadIdAsync(response);
    }

    public static Task<HttpResponseMessage> UploadAsync(HttpClient client, Guid caseId, string fileName, byte[] content)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");

        var form = new MultipartFormDataContent { { file, "file", fileName } };

        return client.PostAsync(new Uri($"/api/cases/{caseId}/evidences", UriKind.Relative), form);
    }

    public static async Task<Guid> UploadPdfAsync(TestSession user, Guid caseId, string fileName = "invoice.pdf")
    {
        HttpResponseMessage response = await UploadAsync(user.Client, caseId, fileName, Pdf(Guid.NewGuid().ToString()));
        response.EnsureSuccessStatusCode();

        return await ReadIdAsync(response);
    }

    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return body.RootElement.Clone();
    }

    private static async Task<Guid> ReadIdAsync(HttpResponseMessage response) =>
        (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
}
