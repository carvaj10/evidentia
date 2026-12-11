using Evidentia.Common.Domain;

namespace Evidentia.Modules.Cases.Domain.Cases;

public static class CaseErrorCatalog
{
    public static readonly IReadOnlyDictionary<string, ErrorCatalogEntry> Entries = new Dictionary<string, ErrorCatalogEntry>
    {
        ["Cases.NotFound"] = new(
            ErrorType.NotFound,
            "No se encontró el caso {caseId}",
            "Case {caseId} was not found"),

        ["Cases.OnlyOwnerCanInvite"] = new(
            ErrorType.Forbidden,
            "Solo quien creó el caso puede invitar a otras personas",
            "Only the case owner can invite other people"),

        ["Cases.OnlyOwnerCanEdit"] = new(
            ErrorType.Forbidden,
            "Solo quien creó el caso puede editarlo",
            "Only the case owner can edit it"),

        ["Cases.CannotInviteOwner"] = new(
            ErrorType.Problem,
            "No puedes invitar a quien creó el caso",
            "The case owner can't be invited"),

        ["Cases.AlreadyMember"] = new(
            ErrorType.Conflict,
            "{email} ya está invitado a este caso",
            "{email} is already invited to this case"),

        ["Cases.MemberLimitReached"] = new(
            ErrorType.Problem,
            "Un caso admite como máximo {max} personas invitadas",
            "A case allows at most {max} invited people"),
    };
}
