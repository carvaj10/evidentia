using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Application.Abstractions.Data;
using Evidentia.Modules.Cases.Application.Cases.CreateCase;
using Evidentia.Modules.Cases.Domain.Cases;

namespace Evidentia.Modules.Cases.UnitTests.Cases;

public sealed class CreateCaseCommandHandlerTests
{
    [Fact]
    public async Task Handle_Should_CreateTheCaseForTheSignedInUser()
    {
        // Arrange
        var userId = Guid.NewGuid();
        ICaseRepository repository = Substitute.For<ICaseRepository>();
        ICasesUnitOfWork unitOfWork = Substitute.For<ICasesUnitOfWork>();
        Case? inserted = null;
        repository.Insert(Arg.Do<Case>(c => inserted = c));
        var handler = new CreateCaseCommandHandler(repository, unitOfWork, CurrentUserStub.Of(userId, "ana@example.com"));

        // Act
        Result<Guid> result = await handler.Handle(new CreateCaseCommand("Unpaid invoice", "Details"), CancellationToken.None);

        // Assert
        inserted.ShouldNotBeNull();
        result.Value.ShouldBe(inserted.Id);
        inserted.OwnerId.ShouldBe(userId);
        inserted.OwnerEmail.ShouldBe("ana@example.com");
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
