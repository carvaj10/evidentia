using Evidentia.Common.Application.Clock;
using Evidentia.Common.Application.EventBus;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Realtime;
using Evidentia.Modules.Evidences.Application.Abstractions.DocumentEngine;
using Evidentia.Modules.Evidences.Application.Evidences.Extraction;
using Evidentia.Modules.Evidences.Application.Evidences.UploadEvidence;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Evidentia.Modules.Evidences.PublicApi.IntegrationEvents;

namespace Evidentia.Modules.Evidences.UnitTests.Evidences;

public sealed class EvidenceEventHandlerTests
{
    private readonly ICaseEventPublisher _publisher = Substitute.For<ICaseEventPublisher>();
    private readonly IMessageScheduler _messageScheduler = Substitute.For<IMessageScheduler>();
    private readonly IEvidenceExtractionSettings _settings = Substitute.For<IEvidenceExtractionSettings>();
    private readonly Guid _evidenceId = Guid.NewGuid();
    private readonly Guid _caseId = Guid.NewGuid();

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task Uploaded_Should_Notify_AndQueueTheExtraction_OnlyIfEnabled(bool extractOnUpload, int expectedQueued)
    {
        // Arrange
        _settings.ExtractOnUpload.Returns(extractOnUpload);
        var handler = new EvidenceUploadedDomainEventHandler(_messageScheduler, _publisher, _settings);

        // Act
        await handler.Handle(new EvidenceUploadedDomainEvent(_evidenceId, _caseId), CancellationToken.None);

        // Assert
        await _publisher.Received(1).PublishAsync(
            _caseId, CaseEventTypes.EvidenceUploaded, Arg.Any<object?>(), Arg.Any<CancellationToken>());
        await _messageScheduler.Received(expectedQueued).EnqueueAsync(
            Arg.Is<ExtractEvidence>(m => m.EvidenceId == _evidenceId), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Processed_Should_NotifyTheCase_AndTellTheOtherModules()
    {
        // Arrange
        IEventBus eventBus = Substitute.For<IEventBus>();
        IDateTimeProvider clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc));
        var domainEvent = new EvidenceProcessedDomainEvent(_evidenceId, _caseId, 3);

        // Act
        await new EvidenceProcessedDomainEventHandler(_publisher, eventBus, clock)
            .Handle(domainEvent, CancellationToken.None);

        // Assert
        await _publisher.Received(1).PublishAsync(
            _caseId, CaseEventTypes.EvidenceProcessed, Arg.Any<object?>(), Arg.Any<CancellationToken>());
        await eventBus.Received(1).PublishAsync(
            Arg.Is<EvidenceProcessedIntegrationEvent>(e =>
                e.Id == domainEvent.Id && e.CaseId == _caseId && e.EvidenceId == _evidenceId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Failed_Should_NotifyTheCase()
    {
        // Act
        await new EvidenceFailedDomainEventHandler(_publisher)
            .Handle(new EvidenceFailedDomainEvent(_evidenceId, _caseId, EvidenceErrors.ExtractionFailed.Code), CancellationToken.None);

        // Assert
        await _publisher.Received(1).PublishAsync(
            _caseId, CaseEventTypes.EvidenceFailed, Arg.Any<object?>(), Arg.Any<CancellationToken>());
    }
}
