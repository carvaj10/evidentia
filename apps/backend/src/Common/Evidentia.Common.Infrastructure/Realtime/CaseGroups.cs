namespace Evidentia.Common.Infrastructure.Realtime;

internal static class CaseGroups
{
    public static string For(Guid caseId) => $"case:{caseId:D}";
}
