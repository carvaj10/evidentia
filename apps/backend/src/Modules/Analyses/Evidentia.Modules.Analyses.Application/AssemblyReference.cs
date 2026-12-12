using System.Reflection;

namespace Evidentia.Modules.Analyses.Application;

public static class AssemblyReference
{
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;
}
