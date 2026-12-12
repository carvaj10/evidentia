using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Clock;
using Evidentia.Common.Application.EventBus;
using Evidentia.Common.Application.Realtime;
using Evidentia.Common.Application.Storage;
using Evidentia.Common.Domain;
using Evidentia.Modules.Analyses.PublicApi;
using Evidentia.Modules.Cases.PublicApi;
using Evidentia.Modules.Evidences.Application.Abstractions.Data;
using Evidentia.Modules.Evidences.Application.Evidences.DeleteEvidence;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Evidentia.Modules.Evidences.PublicApi.IntegrationEvents;

namespace Evidentia.Modules.Evidences.UnitTests.Evidences;

public sealed class DeleteEvidenceCommandHandlerTests
{
    private const string Email = "user@example.com";

    private static readonly Guid UploaderId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();

    private readonly Guid _caseId = Guid.NewGuid();
    private readonly ICaseAccessChecker _caseAccessChecker = Substitute.For<ICaseAccessChecker>();
    private readonly ICasesApi _casesApi = Substitute.For<ICasesApi>();
    private readonly IAnalysesApi _analysesApi = Substitute.For<IAnalysesApi>();
    private readonly IEvidenceRepository _repository = Substitute.For<IEvidenceRepository>();
    private readonly IEvidencesUnitOfWork _unitOfWork = Substitute.For<IEvidencesUnitOfWork>();
    private readonly Evidence _evidence;

    public DeleteEvidenceCommandHandlerTests()
    {
        _evidence = Evidence.Create(
            _caseId, UploaderId, "invoice.pdf", EvidenceFileFormat.FromFileName("invoice.pdf")!, 10, new string('a', 64));
        _caseAccessChecker.CanAccessAsync(_caseId, Arg.Any<Guid>(), Email, Arg.Any<CancellationToken>()).Returns(true);
        _casesApi.GetAsync(_caseId, Arg.Any<CancellationToken>())
            .Returns(new CaseSnapshot(_caseId, OwnerId, "Case", null, "draft", DateTime.UtcNow, DateTime.UtcNow));
        _analysesApi.IsAnalyzingAsync(_caseId, Arg.Any<CancellationToken>()).Returns(false);
        _repository.GetAsync(_evidence.Id, Arg.Any<CancellationToken>()).Returns(_evidence);
    }

    [Theory]
    [MemberData(nameof(AllowedUsers))]
    public async Task Handle_Should_RemoveTheEvidence_ForTheUploaderOrTheCaseOwner(Guid userId)
    {
        // Act
        Result result = await HandleAsync(userId, _caseId, _evidence.Id);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        _repository.Received(1).Remove(_evidence);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    public static TheoryData<Guid> AllowedUsers() => [UploaderId, OwnerId];

    [Fact]
    public async Task Handle_Should_ReturnForbidden_ForAnotherMemberOfTheCase()
    {
        // Act
        Result result = await HandleAsync(Guid.NewGuid(), _caseId, _evidence.Id);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.CannotDelete);
        ShouldNotDelete();
    }

    [Fact]
    public async Task Handle_Should_ReturnConflict_WhileTheCaseIsBeingAnalyzed()
    {
        // Arrange
        _analysesApi.IsAnalyzingAsync(_caseId, Arg.Any<CancellationToken>()).Returns(true);

        // Act
        Result result = await HandleAsync(UploaderId, _caseId, _evidence.Id);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.AnalysisInProgress);
        ShouldNotDelete();
    }

    [Fact]
    public async Task Handle_Should_ReturnNotFound_WhenTheUserCannotSeeTheCase()
    {
        // Arrange
        _caseAccessChecker.CanAccessAsync(_caseId, Arg.Any<Guid>(), Email, Arg.Any<CancellationToken>()).Returns(false);

        // Act
        Result result = await HandleAsync(UploaderId, _caseId, _evidence.Id);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.CaseNotFound(_caseId));
        ShouldNotDelete();
    }

    [Fact]
    public async Task Handle_Should_ReturnNotFound_ForAnEvidenceOfAnotherCase()
    {
        // Arrange
        var otherCaseId = Guid.NewGuid();
        _caseAccessChecker.CanAccessAsync(otherCaseId, Arg.Any<Guid>(), Email, Arg.Any<CancellationToken>()).Returns(true);

        // Act
        Result result = await HandleAsync(UploaderId, otherCaseId, _evidence.Id);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.NotFound(_evidence.Id));
        ShouldNotDelete();
    }

    [Fact]
    public async Task Deleted_Should_RemoveTheFile_AndTellTheOthers()
    {
        // Arrange
        IFileStorage storage = Substitute.For<IFileStorage>();
        IEventBus eventBus = Substitute.For<IEventBus>();
        ICaseEventPublisher publisher = Substitute.For<ICaseEventPublisher>();
        IDateTimeProvider clock = Substitute.For<IDateTimeProvider>();
        var domainEvent = new EvidenceDeletedDomainEvent(_evidence.Id, _caseId, _evidence.StoragePath);

        // Act
        await new EvidenceDeletedDomainEventHandler(storage, eventBus, publisher, clock).Handle(domainEvent, CancellationToken.None);

        // Assert
        await storage.Received(1).DeleteAsync(_evidence.StoragePath, Arg.Any<CancellationToken>());
        await eventBus.Received(1).PublishAsync(
            Arg.Is<EvidenceDeletedIntegrationEvent>(e =>
                e.Id == domainEvent.Id && e.CaseId == _caseId && e.EvidenceId == _evidence.Id),
            Arg.Any<CancellationToken>());
        await publisher.Received(1).PublishAsync(
            _caseId, CaseEventTypes.EvidenceDeleted, Arg.Any<object?>(), Arg.Any<CancellationToken>());
    }

    private void ShouldNotDelete()
    {
        _repository.DidNotReceive().Remove(Arg.Any<Evidence>());
        _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private Task<Result> HandleAsync(Guid userId, Guid caseId, Guid evidenceId)
    {
        var handler = new DeleteEvidenceCommandHandler(
            _caseAccessChecker,
            CurrentUserStub.Of(userId, Email),
            _casesApi,
            _analysesApi,
            _repository,
            _unitOfWork);

        return handler.Handle(new DeleteEvidenceCommand(caseId, evidenceId), CancellationToken.None);
    }
}
