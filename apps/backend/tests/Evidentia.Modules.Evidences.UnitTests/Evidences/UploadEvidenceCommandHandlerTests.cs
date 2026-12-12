using System.Security.Cryptography;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Storage;
using Evidentia.Common.Domain;
using Evidentia.Modules.Evidences.Application.Abstractions.Data;
using Evidentia.Modules.Evidences.Application.Evidences.UploadEvidence;
using Evidentia.Modules.Evidences.Domain.Evidences;

namespace Evidentia.Modules.Evidences.UnitTests.Evidences;

public sealed class UploadEvidenceCommandHandlerTests
{
    private const string Email = "owner@example.com";

    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly byte[] PdfBytes = "%PDF-1.7\nInvoice 001"u8.ToArray();

    private readonly Guid _caseId = Guid.NewGuid();
    private readonly ICaseAccessChecker _caseAccessChecker = Substitute.For<ICaseAccessChecker>();
    private readonly IEvidenceRepository _repository = Substitute.For<IEvidenceRepository>();
    private readonly IEvidencesUnitOfWork _unitOfWork = Substitute.For<IEvidencesUnitOfWork>();
    private readonly IFileStorage _fileStorage = Substitute.For<IFileStorage>();

    public UploadEvidenceCommandHandlerTests()
    {
        _caseAccessChecker.CanAccessAsync(_caseId, UserId, Email, Arg.Any<CancellationToken>()).Returns(true);

        // NSubstitute answers "" for a string by default, which would read as "already uploaded".
        _repository.GetFileNameByHashAsync(_caseId, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((string?)null);
    }

    [Fact]
    public async Task Handle_Should_StoreTheFile_AndSaveTheEvidence()
    {
        // Arrange
        byte[]? stored = null;
        await _fileStorage.SaveAsync(Arg.Any<string>(), Arg.Do<Stream>(s => stored = ReadAll(s)), Arg.Any<CancellationToken>());

        // Act
        Result<Guid> result = await HandleAsync("invoice.pdf", PdfBytes);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        stored.ShouldBe(PdfBytes);
        string expectedHash = Convert.ToHexStringLower(SHA256.HashData(PdfBytes));
        _repository.Received(1).Insert(Arg.Is<Evidence>(e =>
            e.Id == result.Value
            && e.CaseId == _caseId
            && e.UploadedBy == UserId
            && e.Sha256 == expectedHash
            && e.SizeBytes == PdfBytes.Length));
        await _fileStorage.Received(1).SaveAsync(
            $"cases/{_caseId:D}/evidences/{result.Value:D}.pdf", Arg.Any<Stream>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_ReturnCaseNotFound_WhenTheUserCannotSeeTheCase()
    {
        // Arrange
        _caseAccessChecker.CanAccessAsync(_caseId, UserId, Email, Arg.Any<CancellationToken>()).Returns(false);

        // Act
        Result<Guid> result = await HandleAsync("invoice.pdf", PdfBytes);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.CaseNotFound(_caseId));
        await AssertNothingStoredAsync();
    }

    [Fact]
    public async Task Handle_Should_ReturnLimitReached_WhenTheCaseIsFull()
    {
        // Arrange
        _repository.CountInCaseAsync(_caseId, Arg.Any<CancellationToken>()).Returns(Evidence.MaxPerCase);

        // Act
        Result<Guid> result = await HandleAsync("invoice.pdf", PdfBytes);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.LimitReached(Evidence.MaxPerCase));
        await AssertNothingStoredAsync();
    }

    [Fact]
    public async Task Handle_Should_ReturnContentMismatch_WhenTheBytesDoNotMatchTheExtension()
    {
        // Act - a PDF renamed to .png
        Result<Guid> result = await HandleAsync("photo.png", PdfBytes);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.ContentMismatch);
        await AssertNothingStoredAsync();
    }

    [Fact]
    public async Task Handle_Should_ReturnDuplicate_WhenTheCaseHasTheSameFile()
    {
        // Arrange
        _repository.GetFileNameByHashAsync(_caseId, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("first.pdf");

        // Act
        Result<Guid> result = await HandleAsync("copy.pdf", PdfBytes);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.Duplicate("first.pdf"));
        await AssertNothingStoredAsync();
    }

    [Fact]
    public async Task Handle_Should_DeleteTheStoredFile_WhenSavingTheEvidenceFails()
    {
        // Arrange
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException<int>(new TimeoutException("database down")));

        // Act
        Func<Task> act = () => HandleAsync("invoice.pdf", PdfBytes);

        // Assert
        await act.ShouldThrowAsync<TimeoutException>();
        await _fileStorage.Received(1).DeleteAsync(
            Arg.Is<string>(path => path.StartsWith($"cases/{_caseId:D}/evidences/", StringComparison.Ordinal)),
            Arg.Any<CancellationToken>());
    }

    private async Task<Result<Guid>> HandleAsync(string fileName, byte[] content)
    {
        var handler = new UploadEvidenceCommandHandler(
            _caseAccessChecker,
            CurrentUserStub.Of(UserId, Email),
            _repository,
            _unitOfWork,
            _fileStorage);

        await using var stream = new MemoryStream(content);

        return await handler.Handle(new UploadEvidenceCommand(_caseId, fileName, content.Length, stream), CancellationToken.None);
    }

    private async Task AssertNothingStoredAsync()
    {
        await _fileStorage.DidNotReceive().SaveAsync(Arg.Any<string>(), Arg.Any<Stream>(), Arg.Any<CancellationToken>());
        _repository.DidNotReceive().Insert(Arg.Any<Evidence>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static byte[] ReadAll(Stream stream)
    {
        using var copy = new MemoryStream();
        stream.CopyTo(copy);

        return copy.ToArray();
    }
}
