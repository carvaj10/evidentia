using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Evidences.Application.Abstractions.Data;
using Evidentia.Modules.Evidences.Application.Evidences.Extraction;
using Evidentia.Modules.Evidences.Application.Evidences.RequestEvidenceExtraction;
using Evidentia.Modules.Evidences.Domain.Evidences;

namespace Evidentia.Modules.Evidences.UnitTests.Evidences;

public sealed class RequestEvidenceExtractionCommandHandlerTests
{
    private const string Email = "owner@example.com";

    private static readonly Guid UserId = Guid.NewGuid();

    private readonly Guid _caseId = Guid.NewGuid();
    private readonly ICaseAccessChecker _caseAccessChecker = Substitute.For<ICaseAccessChecker>();
    private readonly IEvidenceRepository _repository = Substitute.For<IEvidenceRepository>();
    private readonly IEvidencesUnitOfWork _unitOfWork = Substitute.For<IEvidencesUnitOfWork>();
    private readonly IMessageScheduler _messageScheduler = Substitute.For<IMessageScheduler>();
    private readonly Evidence _evidence;

    public RequestEvidenceExtractionCommandHandlerTests()
    {
        _evidence = Evidence.Create(
            _caseId, UserId, "invoice.pdf", EvidenceFileFormat.FromFileName("invoice.pdf")!, 10, new string('a', 64));
        _caseAccessChecker.CanAccessAsync(_caseId, UserId, Email, Arg.Any<CancellationToken>()).Returns(true);
        _repository.GetAsync(_evidence.Id, Arg.Any<CancellationToken>()).Returns(_evidence);
    }

    [Fact]
    public async Task Handle_Should_QueueTheExtractionAgain_WhenItFailed()
    {
        // Arrange
        _evidence.StartProcessing();
        _evidence.MarkFailed(EvidenceErrors.DocumentEngineUnavailable);

        // Act
        Result result = await HandleAsync(_caseId, _evidence.Id);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        _evidence.Status.ShouldBe(EvidenceStatus.Uploaded);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _messageScheduler.Received(1).EnqueueAsync(
            Arg.Is<ExtractEvidence>(m => m.EvidenceId == _evidence.Id), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_ReturnCaseNotFound_WhenTheUserCannotSeeTheCase()
    {
        // Arrange
        var otherCaseId = Guid.NewGuid();

        // Act
        Result result = await HandleAsync(otherCaseId, _evidence.Id);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.CaseNotFound(otherCaseId));
        await AssertNothingQueuedAsync();
    }

    [Fact]
    public async Task Handle_Should_ReturnNotFound_WhenTheEvidenceIsFromAnotherCase()
    {
        // Arrange - a case the user sees, but not the evidence's
        var otherCaseId = Guid.NewGuid();
        _caseAccessChecker.CanAccessAsync(otherCaseId, UserId, Email, Arg.Any<CancellationToken>()).Returns(true);

        // Act
        Result result = await HandleAsync(otherCaseId, _evidence.Id);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.NotFound(_evidence.Id));
        await AssertNothingQueuedAsync();
    }

    [Fact]
    public async Task Handle_Should_ReturnInvalidStatus_WhileProcessing()
    {
        // Arrange
        _evidence.StartProcessing();

        // Act
        Result result = await HandleAsync(_caseId, _evidence.Id);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.InvalidStatus(_evidence.Id, EvidenceStatus.Processing));
        await AssertNothingQueuedAsync();
    }

    private Task<Result> HandleAsync(Guid caseId, Guid evidenceId) =>
        new RequestEvidenceExtractionCommandHandler(
                _caseAccessChecker,
                CurrentUserStub.Of(UserId, Email),
                _repository,
                _unitOfWork,
                _messageScheduler)
            .Handle(new RequestEvidenceExtractionCommand(caseId, evidenceId), CancellationToken.None);

    private async Task AssertNothingQueuedAsync()
    {
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _messageScheduler.DidNotReceive().EnqueueAsync(Arg.Any<ExtractEvidence>(), Arg.Any<CancellationToken>());
    }
}
