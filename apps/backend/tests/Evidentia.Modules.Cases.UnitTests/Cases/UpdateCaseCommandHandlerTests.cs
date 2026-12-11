using Evidentia.Common.Application.Clock;
using Evidentia.Common.Application.EventBus;
using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Application.Abstractions.Data;
using Evidentia.Modules.Cases.Application.Cases.UpdateCase;
using Evidentia.Modules.Cases.Domain.Cases;
using Evidentia.Modules.Cases.PublicApi.IntegrationEvents;

namespace Evidentia.Modules.Cases.UnitTests.Cases;

public sealed class UpdateCaseCommandHandlerTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();

    private readonly ICaseRepository _repository = Substitute.For<ICaseRepository>();
    private readonly ICasesUnitOfWork _unitOfWork = Substitute.For<ICasesUnitOfWork>();
    private readonly Case _case = Case.Create(OwnerId, "owner@example.com", "Title", "Description");

    public UpdateCaseCommandHandlerTests()
    {
        _repository.GetWithMembersAsync(_case.Id, Arg.Any<CancellationToken>()).Returns(_case);
        _case.Invite("guest@example.com", OwnerId, DateTime.UtcNow);
    }

    [Fact]
    public async Task Handle_Should_SaveTheChanges_WhenTheOwnerEdits()
    {
        // Act
        Result result = await HandleAs(OwnerId, "owner@example.com", _case.Id);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        _case.Title.ShouldBe("New title");
        _case.Description.ShouldBe("New description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_ReturnForbidden_WhenAnInvitedPersonEdits()
    {
        // Act
        Result result = await HandleAs(Guid.NewGuid(), "guest@example.com", _case.Id);

        // Assert
        result.Error.ShouldBe(CaseErrors.OnlyOwnerCanEdit);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_ReturnNotFound_WhenTheUserCannotSeeTheCase()
    {
        // Act
        Result result = await HandleAs(Guid.NewGuid(), "stranger@example.com", _case.Id);

        // Assert
        result.Error.ShouldBe(CaseErrors.NotFound(_case.Id));
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_ReturnNotFound_WhenTheCaseDoesNotExist()
    {
        // Arrange
        var missingId = Guid.NewGuid();

        // Act
        Result result = await HandleAs(OwnerId, "owner@example.com", missingId);

        // Assert
        result.Error.ShouldBe(CaseErrors.NotFound(missingId));
    }

    [Fact]
    public async Task DescriptionChanged_Should_TellTheOtherModules()
    {
        // Arrange
        IEventBus eventBus = Substitute.For<IEventBus>();
        IDateTimeProvider clock = Substitute.For<IDateTimeProvider>();
        var domainEvent = new CaseDescriptionChangedDomainEvent(_case.Id);

        // Act
        await new CaseDescriptionChangedDomainEventHandler(eventBus, clock).Handle(domainEvent, CancellationToken.None);

        // Assert
        await eventBus.Received(1).PublishAsync(
            Arg.Is<CaseDescriptionChangedIntegrationEvent>(e => e.Id == domainEvent.Id && e.CaseId == _case.Id),
            Arg.Any<CancellationToken>());
    }

    private Task<Result> HandleAs(Guid userId, string email, Guid caseId)
    {
        var handler = new UpdateCaseCommandHandler(_repository, _unitOfWork, CurrentUserStub.Of(userId, email));

        return handler.Handle(new UpdateCaseCommand(caseId, "New title", "New description"), CancellationToken.None);
    }
}
