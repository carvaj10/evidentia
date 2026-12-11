using Evidentia.Common.Application.Clock;
using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Application.Abstractions.Data;
using Evidentia.Modules.Cases.Application.Cases.InviteCaseMember;
using Evidentia.Modules.Cases.Domain.Cases;

namespace Evidentia.Modules.Cases.UnitTests.Cases;

public sealed class InviteCaseMemberCommandHandlerTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();

    private readonly ICaseRepository _repository = Substitute.For<ICaseRepository>();
    private readonly ICasesUnitOfWork _unitOfWork = Substitute.For<ICasesUnitOfWork>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly Case _case = Case.Create(OwnerId, "owner@example.com", "Case", null);

    public InviteCaseMemberCommandHandlerTests()
    {
        _repository.GetWithMembersAsync(_case.Id, Arg.Any<CancellationToken>()).Returns(_case);
    }

    [Fact]
    public async Task Handle_Should_AddTheMember_WhenTheOwnerInvites()
    {
        // Act
        Result result = await HandleAs(OwnerId, "owner@example.com", _case.Id, "guest@example.com");

        // Assert
        result.IsSuccess.ShouldBeTrue();
        _repository.Received(1).AddMember(Arg.Is<CaseMember>(m => m.Email == "guest@example.com"));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_ReturnNotFound_WhenTheCaseDoesNotExist()
    {
        // Act
        var missingId = Guid.NewGuid();
        Result result = await HandleAs(OwnerId, "owner@example.com", missingId, "guest@example.com");

        // Assert
        result.Error.ShouldBe(CaseErrors.NotFound(missingId));
    }

    [Fact]
    public async Task Handle_Should_ReturnNotFound_WhenTheUserCannotSeeTheCase()
    {
        // Act
        Result result = await HandleAs(Guid.NewGuid(), "stranger@example.com", _case.Id, "guest@example.com");

        // Assert
        result.Error.ShouldBe(CaseErrors.NotFound(_case.Id));
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_ReturnForbidden_WhenAnInvitedUserInvites()
    {
        // Arrange
        _case.Invite("guest@example.com", OwnerId, DateTime.UtcNow);

        // Act
        Result result = await HandleAs(Guid.NewGuid(), "guest@example.com", _case.Id, "friend@example.com");

        // Assert
        result.Error.ShouldBe(CaseErrors.OnlyOwnerCanInvite);
        _repository.DidNotReceive().AddMember(Arg.Any<CaseMember>());
    }

    private Task<Result> HandleAs(Guid userId, string email, Guid caseId, string inviteeEmail)
    {
        var handler = new InviteCaseMemberCommandHandler(_repository, _unitOfWork, CurrentUserStub.Of(userId, email), _clock);

        return handler.Handle(new InviteCaseMemberCommand(caseId, inviteeEmail), CancellationToken.None);
    }
}
