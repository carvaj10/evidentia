using Evidentia.Common.Domain;

namespace Evidentia.Modules.Cases.Domain.Cases;

// A dispute case. Visible only to its owner and to the people the owner invited by email
// (an invitation works before the invited person ever signs in).
public sealed class Case : Entity
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 4000;
    public const int MaxMembers = 50;

    private readonly List<CaseMember> _members = [];

    private Case()
    {
    }

    // Users live in the Identity module: kept by value, never a foreign key across schemas.
    public Guid OwnerId { get; private set; }

    // Snapshot of the owner's email at creation, to show it to the members without reading the
    // Identity module.
    public string OwnerEmail { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public CaseStatus Status { get; private set; }

    public IReadOnlyCollection<CaseMember> Members => _members.ToList();

    public static Case Create(Guid ownerId, string ownerEmail, string title, string? description)
    {
        return new Case
        {
            OwnerId = ownerId,
            OwnerEmail = EmailAddress.Normalize(ownerEmail),
            Title = title.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Status = CaseStatus.Draft,
        };
    }

    public bool IsOwner(Guid userId) => OwnerId == userId;

    // Only the owner edits: the description is their account of what happened. A new
    // description makes the case analyses outdated (they may cite the old one).
    public Result Update(Guid userId, string title, string? description)
    {
        if (!IsOwner(userId))
        {
            return Result.Failure(CaseErrors.OnlyOwnerCanEdit);
        }

        string? newDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

        if (newDescription != Description)
        {
            Raise(new CaseDescriptionChangedDomainEvent(Id));
        }

        Title = title.Trim();
        Description = newDescription;

        return Result.Success();
    }

    public bool CanBeSeenBy(Guid userId, string email)
    {
        string normalized = EmailAddress.Normalize(email);

        return IsOwner(userId) || _members.Exists(m => m.Email == normalized);
    }

    // Only the owner invites: an invited person can see the case but not share it further.
    public Result<CaseMember> Invite(string email, Guid invitedBy, DateTime utcNow)
    {
        if (!IsOwner(invitedBy))
        {
            return Result.Failure<CaseMember>(CaseErrors.OnlyOwnerCanInvite);
        }

        string normalized = EmailAddress.Normalize(email);

        if (normalized == OwnerEmail)
        {
            return Result.Failure<CaseMember>(CaseErrors.CannotInviteOwner);
        }

        if (_members.Exists(m => m.Email == normalized))
        {
            return Result.Failure<CaseMember>(CaseErrors.AlreadyMember(normalized));
        }

        if (_members.Count >= MaxMembers)
        {
            return Result.Failure<CaseMember>(CaseErrors.MemberLimitReached(MaxMembers));
        }

        var member = CaseMember.Create(Id, normalized, invitedBy, utcNow);
        _members.Add(member);

        return member;
    }
}
