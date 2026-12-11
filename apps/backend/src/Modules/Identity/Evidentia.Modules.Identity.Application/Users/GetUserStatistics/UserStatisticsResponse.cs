namespace Evidentia.Modules.Identity.Application.Users.GetUserStatistics;

// NewUsersLastMonth: first sign-in in the last 30 days. ActiveUsersLastWeek: signed in during
// the last 7 days.
public sealed record UserStatisticsResponse(
    int TotalUsers,
    int TeamUsers,
    int ClientUsers,
    int NewUsersLastMonth,
    int ActiveUsersLastWeek);
