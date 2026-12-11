namespace Evidentia.Modules.Cases.Application.Cases.GetCaseStatistics;

// Aggregates only: the Evidentia team sees how the platform is used, not the content of cases.
// NewCasesLastMonth: created in the last 30 days.
public sealed record CaseStatisticsResponse(
    int TotalCases,
    int NewCasesLastMonth,
    int UsersWithCases,
    int TotalInvitations,
    CaseStatusCounts ByStatus);

public sealed record CaseStatusCounts(int Draft, int Collecting, int Analyzing, int Negotiating, int Closed);
