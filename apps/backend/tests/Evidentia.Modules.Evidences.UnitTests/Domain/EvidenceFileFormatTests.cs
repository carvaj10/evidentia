using System.Text;
using Evidentia.Modules.Evidences.Domain.Evidences;

namespace Evidentia.Modules.Evidences.UnitTests.Domain;

public sealed class EvidenceFileFormatTests
{
    [Theory]
    [InlineData("invoice.pdf", EvidenceType.Pdf, "application/pdf")]
    [InlineData("INVOICE.PDF", EvidenceType.Pdf, "application/pdf")]
    [InlineData("photo.jpeg", EvidenceType.Image, "image/jpeg")]
    [InlineData("photo.webp", EvidenceType.Image, "image/webp")]
    [InlineData("contract.docx", EvidenceType.Document, "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("WhatsApp Chat.txt", EvidenceType.Whatsapp, "text/plain")]
    [InlineData("WhatsApp Chat.zip", EvidenceType.Whatsapp, "application/zip")]
    [InlineData("invoice.pdf ", EvidenceType.Pdf, "application/pdf")]
    public void FromFileName_Should_RecognizeSupportedExtensions(string fileName, EvidenceType type, string contentType)
    {
        // Act
        EvidenceFileFormat? format = EvidenceFileFormat.FromFileName(fileName);

        // Assert
        format.ShouldNotBeNull();
        format.Type.ShouldBe(type);
        format.ContentType.ShouldBe(contentType);
    }

    [Theory]
    [InlineData("setup.exe")]
    [InlineData("page.html")]
    [InlineData("drawing.svg")]
    [InlineData("no-extension")]
    [InlineData("")]
    [InlineData(null)]
    public void FromFileName_Should_RejectEverythingElse(string? fileName)
    {
        // Act
        EvidenceFileFormat? format = EvidenceFileFormat.FromFileName(fileName);

        // Assert
        format.ShouldBeNull();
    }

    [Theory]
    [InlineData("a.pdf", "%PDF-1.7\n", true)]
    [InlineData("a.pdf", "PK\u0003\u0004", false)]
    [InlineData("a.png", "\u0089PNG\r\n\u001a\n", true)]
    [InlineData("a.webp", "RIFF\u0000\u0000\u0000\u0000WEBP", true)]
    [InlineData("a.webp", "RIFF\u0000\u0000\u0000\u0000WAVE", false)]
    [InlineData("a.zip", "PK\u0003\u0004", true)]
    [InlineData("a.txt", "[10/03/26, 9:15] Ana: hola", true)]
    [InlineData("a.txt", "MZ\u0000\u0000", false)]
    [InlineData("a.txt", "", false)]
    public void Matches_Should_CheckTheFirstBytes(string fileName, string header, bool expected)
    {
        // Arrange - Latin-1 keeps every char as one byte (0x89 included)
        byte[] bytes = Encoding.Latin1.GetBytes(header);

        // Act
        bool matches = EvidenceFileFormat.FromFileName(fileName)!.Matches(bytes);

        // Assert
        matches.ShouldBe(expected);
    }
}
