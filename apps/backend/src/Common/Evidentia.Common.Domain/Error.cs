namespace Evidentia.Common.Domain;

// Errors carry no display text - only a stable Code and raw Parameters. The ES/EN message
// templates live in the error catalog (see ErrorCatalogEntry), keyed by Code and served to the
// frontend via GET error-catalog. This keeps display copy out of the backend entirely.
public record Error
{
    public static readonly Error None = new(string.Empty, ErrorType.Failure);
    public static readonly Error NullValue = new("General.Null", ErrorType.Failure);

    public Error(string code, ErrorType type, object? parameters = null)
    {
        Code = code;
        Type = type;
        Parameters = ObjectToDictionaryConverter.Convert(parameters);
    }

    public string Code { get; }

    public ErrorType Type { get; }

    public IReadOnlyDictionary<string, object?> Parameters { get; }

    public static Error Failure(string code, object? parameters = null) =>
        new(code, ErrorType.Failure, parameters);

    public static Error NotFound(string code, object? parameters = null) =>
        new(code, ErrorType.NotFound, parameters);

    public static Error Problem(string code, object? parameters = null) =>
        new(code, ErrorType.Problem, parameters);

    public static Error Conflict(string code, object? parameters = null) =>
        new(code, ErrorType.Conflict, parameters);

    public static Error Validation(string code, object? parameters = null) =>
        new(code, ErrorType.Validation, parameters);

    public static Error Forbidden(string code, object? parameters = null) =>
        new(code, ErrorType.Forbidden, parameters);

    public static Error Unauthorized(string code, object? parameters = null) =>
        new(code, ErrorType.Unauthorized, parameters);

    // Catalog-independent text for logs and internal messages - never sent to API clients.
    public string ToDebugString() =>
        Parameters.Count == 0
            ? Code
            : $"{Code} ({string.Join(", ", Parameters.Select(p => $"{p.Key}={p.Value}"))})";

    // Dictionary<> has reference equality, so the compiler-generated record Equals would treat
    // two otherwise identical errors (two separate CaseErrors.NotFound(id) calls) as different.
    // Parameters are compared by content instead - tests and Result comparisons rely on it.
    public virtual bool Equals(Error? other) =>
        other is not null
        && GetType() == other.GetType()
        && Code == other.Code
        && Type == other.Type
        && ParametersEqual(Parameters, other.Parameters);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Code);
        hash.Add(Type);

        foreach (KeyValuePair<string, object?> parameter in Parameters.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            hash.Add(parameter.Key);
            hash.Add(parameter.Value);
        }

        return hash.ToHashCode();
    }

    private static bool ParametersEqual(IReadOnlyDictionary<string, object?> left, IReadOnlyDictionary<string, object?> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        foreach (KeyValuePair<string, object?> parameter in left)
        {
            if (!right.TryGetValue(parameter.Key, out object? value) || !Equals(parameter.Value, value))
            {
                return false;
            }
        }

        return true;
    }
}
