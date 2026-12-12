namespace Evidentia.Common.Domain;

public static class ValidationErrorCatalog
{
    public static readonly IReadOnlyDictionary<string, ErrorCatalogEntry> Entries = new Dictionary<string, ErrorCatalogEntry>
    {
        [ValidationCodes.Required] = new(
            ErrorType.Validation,
            "El campo {field} es obligatorio",
            "The {field} field is required"),

        [ValidationCodes.MaxLength] = new(
            ErrorType.Validation,
            "El campo {field} no debe superar los {max} caracteres",
            "The {field} field must not exceed {max} characters"),

        [ValidationCodes.MinLength] = new(
            ErrorType.Validation,
            "El campo {field} debe tener al menos {min} caracteres",
            "The {field} field must be at least {min} characters"),

        [ValidationCodes.InvalidEmail] = new(
            ErrorType.Validation,
            "El campo {field} debe tener un formato de correo válido",
            "The {field} field must be a valid email address"),

        [ValidationCodes.InvalidEnum] = new(
            ErrorType.Validation,
            "El valor del campo {field} no es válido",
            "The {field} field has an invalid value"),

        [ValidationCodes.InvalidFormat] = new(
            ErrorType.Validation,
            "El campo {field} tiene un formato inválido",
            "The {field} field has an invalid format"),

        [ValidationCodes.MustBeGreaterThan] = new(
            ErrorType.Validation,
            "El campo {field} debe ser mayor que {min}",
            "The {field} field must be greater than {min}"),

        [ValidationCodes.MustBeGreaterThanOrEqualTo] = new(
            ErrorType.Validation,
            "El campo {field} debe ser mayor o igual que {min}",
            "The {field} field must be greater than or equal to {min}"),

        [ValidationCodes.MustBeLessThanOrEqualTo] = new(
            ErrorType.Validation,
            "El campo {field} debe ser menor o igual que {max}",
            "The {field} field must be less than or equal to {max}"),

        [ValidationCodes.MustBeBetween] = new(
            ErrorType.Validation,
            "El campo {field} debe estar entre {min} y {max}",
            "The {field} field must be between {min} and {max}"),

        [ValidationCodes.NotUnique] = new(
            ErrorType.Validation,
            "El campo {field} debe tener valores únicos",
            "The {field} field must have unique values"),

        [ValidationCodes.MustBeEmpty] = new(
            ErrorType.Validation,
            "El campo {field} debe estar vacío",
            "The {field} field must be empty"),

        [ValidationCodes.FileTooLarge] = new(
            ErrorType.Validation,
            "El archivo {field} supera el tamaño máximo de {maxBytes} bytes",
            "The {field} file exceeds the maximum size of {maxBytes} bytes"),

        [ValidationCodes.UnsupportedFileType] = new(
            ErrorType.Validation,
            "El tipo de archivo de {field} no está permitido",
            "The file type of {field} is not allowed"),

        [ValidationError.ValidationCode] = new(
            ErrorType.Validation,
            "Se encontraron uno o más errores de validación",
            "One or more validation errors occurred"),
    };
}
