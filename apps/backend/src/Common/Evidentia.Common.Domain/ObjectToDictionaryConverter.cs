using System.Collections.Concurrent;
using System.Reflection;

namespace Evidentia.Common.Domain;

internal static class ObjectToDictionaryConverter
{
    private static readonly IReadOnlyDictionary<string, object?> Empty = new Dictionary<string, object?>();
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> PropertyCache = new();

    public static IReadOnlyDictionary<string, object?> Convert(object? parameters)
    {
        if (parameters is null)
        {
            return Empty;
        }

        if (parameters is IReadOnlyDictionary<string, object?> dictionaryParameters)
        {
            return dictionaryParameters;
        }

        PropertyInfo[] properties = PropertyCache.GetOrAdd(parameters.GetType(), t => t.GetProperties());

        var dictionary = new Dictionary<string, object?>(properties.Length);

        foreach (PropertyInfo property in properties)
        {
            dictionary[property.Name] = property.GetValue(parameters);
        }

        return dictionary;
    }
}
