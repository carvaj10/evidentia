namespace Evidentia.Common.Domain;

public sealed record ValidationError : Error
{
    public const string ValidationCode = "General.Validation";

    public ValidationError(Error[] errors)
        : base(ValidationCode, ErrorType.Validation)
    {
        Errors = errors;
    }

    public Error[] Errors { get; }

    public static ValidationError FromResults(IEnumerable<Result> results) =>
        new(results.Where(r => r.IsFailure).Select(r => r.Error).ToArray());
}
