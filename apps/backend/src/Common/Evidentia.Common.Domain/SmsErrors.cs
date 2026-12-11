namespace Evidentia.Common.Domain;

// Permanent failures of ISmsSender (Amazon SNS). Texts in CommonErrorCatalog.
public static class SmsErrors
{
    public static readonly Error InvalidPhoneNumber = Error.Problem("Sms.InvalidPhoneNumber");

    public static readonly Error Rejected = Error.Failure("Sms.Rejected");
}
