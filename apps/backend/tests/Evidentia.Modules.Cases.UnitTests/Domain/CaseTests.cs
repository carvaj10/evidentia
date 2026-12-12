using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Domain.Cases;

namespace Evidentia.Modules.Cases.UnitTests.Domain;

public sealed class CaseTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly DateTime UtcNow = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_Should_StartAsADraftOwnedByTheUser()
    {
        var @case = Case.Create(OwnerId, "Owner@Example.com", "  Unpaid invoice ", " ");

        @case.OwnerId.ShouldBe(OwnerId);
        @case.OwnerEmail.ShouldBe("owner@example.com");
        @case.Title.ShouldBe("Unpaid invoice");
        @case.Description.ShouldBeNull();
        @case.Status.ShouldBe(CaseStatus.Draft);
        @case.Members.ShouldBeEmpty();
    }

    [Fact]
    public void Invite_Should_AddANormalizedMember_WhenTheOwnerInvites()
    {
        var @case = Case.Create(OwnerId, "owner@example.com", "Case", null);

        Result<CaseMember> result = @case.Invite(" Guest@Example.com ", OwnerId, UtcNow);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Email.ShouldBe("guest@example.com");
        result.Value.CaseId.ShouldBe(@case.Id);
        result.Value.InvitedBy.ShouldBe(OwnerId);
        result.Value.InvitedAt.ShouldBe(UtcNow);
        @case.Members.ShouldHaveSingleItem();
    }

    [Fact]
    public void Invite_Should_Fail_WhenSomeoneElseInvites()
    {
        var @case = Case.Create(OwnerId, "owner@example.com", "Case", null);

        Result<CaseMember> result = @case.Invite("guest@example.com", Guid.NewGuid(), UtcNow);

        result.Error.ShouldBe(CaseErrors.OnlyOwnerCanInvite);
        @case.Members.ShouldBeEmpty();
    }

    [Fact]
    public void Invite_Should_Fail_ForTheOwnerEmail()
    {
        var @case = Case.Create(OwnerId, "owner@example.com", "Case", null);

        Result<CaseMember> result = @case.Invite("OWNER@example.com", OwnerId, UtcNow);

        result.Error.ShouldBe(CaseErrors.CannotInviteOwner);
    }

    [Fact]
    public void Invite_Should_Fail_WhenTheEmailIsAlreadyInvited()
    {
        var @case = Case.Create(OwnerId, "owner@example.com", "Case", null);
        @case.Invite("guest@example.com", OwnerId, UtcNow);

        Result<CaseMember> result = @case.Invite("Guest@example.com", OwnerId, UtcNow);

        result.Error.Code.ShouldBe("Cases.AlreadyMember");
        @case.Members.Count.ShouldBe(1);
    }

    [Fact]
    public void Invite_Should_Fail_WhenTheMemberLimitIsReached()
    {
        var @case = Case.Create(OwnerId, "owner@example.com", "Case", null);
        for (int i = 0; i < Case.MaxMembers; i++)
        {
            @case.Invite($"guest{i}@example.com", OwnerId, UtcNow).IsSuccess.ShouldBeTrue();
        }

        Result<CaseMember> result = @case.Invite("one-more@example.com", OwnerId, UtcNow);

        result.Error.Code.ShouldBe("Cases.MemberLimitReached");
    }

    [Fact]
    public void CanBeSeenBy_Should_AllowTheOwnerAndInvitedEmailsOnly()
    {
        var @case = Case.Create(OwnerId, "owner@example.com", "Case", null);
        @case.Invite("guest@example.com", OwnerId, UtcNow);

        @case.CanBeSeenBy(OwnerId, "owner@example.com").ShouldBeTrue();
        @case.CanBeSeenBy(Guid.NewGuid(), "GUEST@example.com").ShouldBeTrue();
        @case.CanBeSeenBy(Guid.NewGuid(), "stranger@example.com").ShouldBeFalse();
    }

    [Fact]
    public void Update_Should_ReplaceTitleAndDescription_AndRaiseDescriptionChanged()
    {
        // Arrange
        var @case = Case.Create(OwnerId, "owner@example.com", "Old title", "Old description");

        // Act
        Result result = @case.Update(OwnerId, "  New title ", "  New description  ");

        // Assert
        result.IsSuccess.ShouldBeTrue();
        @case.Title.ShouldBe("New title");
        @case.Description.ShouldBe("New description");
        @case.DomainEvents.OfType<CaseDescriptionChangedDomainEvent>().Single().CaseId.ShouldBe(@case.Id);
    }

    [Theory]
    [InlineData("Same description", "Same description")]
    [InlineData("Same description", "  Same description ")]
    [InlineData(null, "   ")]
    public void Update_Should_NotRaiseDescriptionChanged_WhenOnlyTheTitleChanges(string? before, string? after)
    {
        // Arrange
        var @case = Case.Create(OwnerId, "owner@example.com", "Old title", before);

        // Act
        @case.Update(OwnerId, "New title", after);

        // Assert
        @case.Title.ShouldBe("New title");
        @case.DomainEvents.OfType<CaseDescriptionChangedDomainEvent>().ShouldBeEmpty();
    }

    [Fact]
    public void Update_Should_RemoveTheDescription_WhenBlank()
    {
        // Arrange
        var @case = Case.Create(OwnerId, "owner@example.com", "Title", "Description");

        // Act
        @case.Update(OwnerId, "Title", "  ");

        // Assert
        @case.Description.ShouldBeNull();
        @case.DomainEvents.OfType<CaseDescriptionChangedDomainEvent>().ShouldHaveSingleItem();
    }

    [Fact]
    public void Update_Should_Fail_WhenSomeoneElseEdits()
    {
        // Arrange
        var @case = Case.Create(OwnerId, "owner@example.com", "Title", "Description");
        @case.Invite("guest@example.com", OwnerId, UtcNow);

        // Act
        Result result = @case.Update(Guid.NewGuid(), "Hijacked", null);

        // Assert
        result.Error.ShouldBe(CaseErrors.OnlyOwnerCanEdit);
        @case.Title.ShouldBe("Title");
        @case.Description.ShouldBe("Description");
    }
}
