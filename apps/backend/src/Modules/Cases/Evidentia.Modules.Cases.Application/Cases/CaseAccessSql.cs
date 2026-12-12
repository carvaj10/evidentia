namespace Evidentia.Modules.Cases.Application.Cases;

// The one definition of "who can see a case" for the Dapper queries (alias c = cases.cases):
// its owner, or someone invited with the email they signed in with. Parameters: @UserId, @Email.
// The domain twin is Case.CanBeSeenBy; CaseAccessChecker (Infrastructure) reuses this fragment.
public static class CaseAccessSql
{
    public const string VisibleToUser =
        """
        (c.owner_id = @UserId
         OR EXISTS (SELECT 1 FROM cases.case_members m WHERE m.case_id = c.id AND m.email = @Email))
        """;
}
