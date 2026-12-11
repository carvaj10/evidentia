using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Identity.Application.Users.GetUserStatistics;

public sealed record GetUserStatisticsQuery : IQuery<UserStatisticsResponse>;
