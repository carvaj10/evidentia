using Evidentia.Common.Domain;
using Evidentia.Modules.Evidences.Application.Abstractions.Data;
using Evidentia.Modules.Evidences.Application.Abstractions.DocumentEngine;
using Evidentia.Modules.Evidences.Application.Evidences.Extraction;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Microsoft.Extensions.Logging.Abstractions;

namespace Evidentia.Modules.Evidences.UnitTests.Evidences;

public sealed class ExtractEvidenceHandlerTests
{
    private readonly IEvidenceRepository _repository = Substitute.For<IEvidenceRepository>();
    private readonly IEvidencesUnitOfWork _unitOfWork = Substitute.For<IEvidencesUnitOfWork>();
    private readonly IDocumentEngineClient _engine = Substitute.For<IDocumentEngineClient>();
    private readonly Evidence _evidence = Evidence.Create(
        Guid.NewGuid(), Guid.NewGuid(), "invoice.pdf", EvidenceFileFormat.FromFileName("invoice.pdf")!, 10, new string('a', 64));

    public ExtractEvidenceHandlerTests()
    {
        _repository.GetAsync(_evidence.Id, Arg.Any<CancellationToken>()).Returns(_evidence);
    }

    [Fact]
    public async Task Handle_Should_KeepTheEnginePages_AndMarkProcessed()
    {
        // Arrange
        EngineReturns(new DocumentExtraction([new ExtractedPage(1, "Invoice"), new ExtractedPage(2, "Warranty")]));

        // Act
        await HandleAsync();

        // Assert
        _evidence.Status.ShouldBe(EvidenceStatus.Processed);
        _evidence.Pages.Select(p => p.Text).ShouldBe(["Invoice", "Warranty"]);
        await _engine.Received(1).ExtractAsync(
            new DocumentExtractionRequest(_evidence.Id, _evidence.CaseId, _evidence.StoragePath, EvidenceType.Pdf, "application/pdf"),
            Arg.Any<CancellationToken>());

        // Once to show "processing" while the engine works, once with the result.
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_MarkFailed_WithTheEngineError()
    {
        // Arrange
        EngineReturns(Result.Failure<DocumentExtraction>(EvidenceErrors.ExtractionFailed));

        // Act
        await HandleAsync();

        // Assert
        _evidence.Status.ShouldBe(EvidenceStatus.Failed);
        _evidence.FailureCode.ShouldBe(EvidenceErrors.ExtractionFailed.Code);
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_LeaveAProcessedEvidenceAlone()
    {
        // Arrange
        _evidence.StartProcessing();
        _evidence.MarkProcessed([EvidencePage.Create(1, "Invoice")]);

        // Act
        await HandleAsync();

        // Assert
        await _engine.DidNotReceive().ExtractAsync(Arg.Any<DocumentExtractionRequest>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_DoNothing_WhenTheEvidenceDoesNotExist()
    {
        // Act
        await new ExtractEvidenceHandler(_repository, _unitOfWork, _engine, NullLogger<ExtractEvidenceHandler>.Instance)
            .Handle(new ExtractEvidence(Guid.NewGuid()), CancellationToken.None);

        // Assert
        await _engine.DidNotReceive().ExtractAsync(Arg.Any<DocumentExtractionRequest>(), Arg.Any<CancellationToken>());
    }

    private void EngineReturns(Result<DocumentExtraction> result) =>
        _engine.ExtractAsync(Arg.Any<DocumentExtractionRequest>(), Arg.Any<CancellationToken>()).Returns(result);

    private Task HandleAsync() =>
        new ExtractEvidenceHandler(_repository, _unitOfWork, _engine, NullLogger<ExtractEvidenceHandler>.Instance)
            .Handle(new ExtractEvidence(_evidence.Id), CancellationToken.None);
}
