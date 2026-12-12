namespace Evidentia.Modules.Cases.Domain.Cases;

// Values of packages/contracts/case.schema.json (status). Native Postgres enum cases.case_status,
// labels in snake_case.
public enum CaseStatus
{
    Draft,
    Collecting,
    Analyzing,
    Negotiating,
    Closed,
}
