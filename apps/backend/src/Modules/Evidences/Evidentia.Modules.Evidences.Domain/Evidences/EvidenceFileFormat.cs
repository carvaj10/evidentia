namespace Evidentia.Modules.Evidences.Domain.Evidences;

// The file formats an evidence can have. The format comes from the file extension and is then
// checked against the file's first bytes, so a renamed file can't pass for another format. The
// content type is derived here: the one the browser sends is never trusted.
public sealed class EvidenceFileFormat
{
    // Enough bytes to recognize every supported signature.
    public const int HeaderLength = 12;

    private static readonly byte[] Zip = [0x50, 0x4B, 0x03, 0x04];

    private static readonly Dictionary<string, EvidenceFileFormat> ByExtension = new(StringComparer.Ordinal)
    {
        [".pdf"] = new(".pdf", EvidenceType.Pdf, "application/pdf", (0, "%PDF-"u8.ToArray())),
        [".jpg"] = new(".jpg", EvidenceType.Image, "image/jpeg", (0, [0xFF, 0xD8, 0xFF])),
        [".jpeg"] = new(".jpeg", EvidenceType.Image, "image/jpeg", (0, [0xFF, 0xD8, 0xFF])),
        [".png"] = new(".png", EvidenceType.Image, "image/png", (0, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])),
        [".webp"] = new(".webp", EvidenceType.Image, "image/webp", (0, "RIFF"u8.ToArray()), (8, "WEBP"u8.ToArray())),
        [".docx"] = new(
            ".docx",
            EvidenceType.Document,
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            (0, Zip)),

        // WhatsApp's "Export chat" produces a .txt (without media) or a .zip (with media). No
        // other plain-text exports are expected yet.
        [".txt"] = new(".txt", EvidenceType.Whatsapp, "text/plain"),
        [".zip"] = new(".zip", EvidenceType.Whatsapp, "application/zip", (0, Zip)),
    };

    private readonly (int Offset, byte[] Bytes)[] _signature;

    private EvidenceFileFormat(string extension, EvidenceType type, string contentType, params (int Offset, byte[] Bytes)[] signature)
    {
        Extension = extension;
        Type = type;
        ContentType = contentType;
        _signature = signature;
    }

    public static IReadOnlyCollection<string> SupportedExtensions => ByExtension.Keys;

    // Lower case, with the dot: ".pdf". Also the extension of the stored file.
    public string Extension { get; }

    public EvidenceType Type { get; }

    public string ContentType { get; }

    public static EvidenceFileFormat? FromFileName(string? fileName)
    {
        // Trailing spaces are dropped from the stored name too (Evidence.CleanFileName).
        string extension = Path.GetExtension((fileName ?? string.Empty).TrimEnd()).ToLowerInvariant();

        return ByExtension.GetValueOrDefault(extension);
    }

    // header: the first bytes of the file (HeaderLength, or fewer if the file is shorter).
    public bool Matches(ReadOnlySpan<byte> header)
    {
        // Plain text has no signature: it only has to look like text (UTF-8 has no NUL bytes).
        if (_signature.Length == 0)
        {
            return !header.IsEmpty && !header.Contains((byte)0);
        }

        foreach ((int offset, byte[] bytes) in _signature)
        {
            if (header.Length < offset + bytes.Length || !header.Slice(offset, bytes.Length).SequenceEqual(bytes))
            {
                return false;
            }
        }

        return true;
    }
}
