namespace Evidentia.Common.Domain;

// Small, reusable set of generic validation error codes shared by every FluentValidation rule in
// every module, instead of one bespoke code per field. Each rule passes the offending field name
// (and any limit) as Parameters via .WithState(_ => new { field, ... }); the ES/EN templates live
// in ValidationErrorCatalog.
public static class ValidationCodes
{
    public const string Required = "Validation.Required";
    public const string MaxLength = "Validation.MaxLength";
    public const string MinLength = "Validation.MinLength";
    public const string InvalidEmail = "Validation.InvalidEmail";
    public const string InvalidEnum = "Validation.InvalidEnum";
    public const string InvalidFormat = "Validation.InvalidFormat";
    public const string MustBeGreaterThan = "Validation.MustBeGreaterThan";
    public const string MustBeGreaterThanOrEqualTo = "Validation.MustBeGreaterThanOrEqualTo";
    public const string MustBeLessThanOrEqualTo = "Validation.MustBeLessThanOrEqualTo";
    public const string MustBeBetween = "Validation.MustBeBetween";
    public const string NotUnique = "Validation.NotUnique";
    public const string MustBeEmpty = "Validation.MustBeEmpty";
    public const string FileTooLarge = "Validation.FileTooLarge";
    public const string UnsupportedFileType = "Validation.UnsupportedFileType";
}
