using System.Reflection;

namespace Evidentia.Modules.Evidences.Application;

public static class AssemblyReference
{
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;
}
