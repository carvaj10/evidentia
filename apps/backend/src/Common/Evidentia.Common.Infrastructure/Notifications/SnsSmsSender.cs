using System.Text.RegularExpressions;
using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Evidentia.Common.Application.Notifications;
using Evidentia.Common.Domain;
using Evidentia.Common.Infrastructure.Aws;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Evidentia.Common.Infrastructure.Notifications;

// Amazon SNS, publishing straight to a phone number (no topic). Same error policy as
// SesEmailSender. Phone numbers and texts are personal data: they are never logged.
internal sealed partial class SnsSmsSender(
    IAmazonSimpleNotificationService sns,
    IOptionsMonitor<AwsOptions> options,
    ILogger<SnsSmsSender> logger) : ISmsSender
{
    private const string SmsTypeAttribute = "AWS.SNS.SMS.SMSType";
    private const string SenderIdAttribute = "AWS.SNS.SMS.SenderID";

    public async Task<Result> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(message.Text);

        string? phoneNumber = NormalizePhoneNumber(message.PhoneNumber);

        if (phoneNumber is null)
        {
            return Result.Failure(SmsErrors.InvalidPhoneNumber);
        }

        AwsOptions.SnsOptions settings = options.CurrentValue.Sns;

        var attributes = new Dictionary<string, MessageAttributeValue>
        {
            [SmsTypeAttribute] = new() { DataType = "String", StringValue = settings.SmsType },
        };

        if (!string.IsNullOrWhiteSpace(settings.SenderId))
        {
            attributes[SenderIdAttribute] = new() { DataType = "String", StringValue = settings.SenderId };
        }

        var request = new PublishRequest
        {
            PhoneNumber = phoneNumber,
            Message = message.Text,
            MessageAttributes = attributes,
        };

        try
        {
            PublishResponse response = await sns.PublishAsync(request, cancellationToken);
            LogSmsSent(logger, response.MessageId);

            return Result.Success();
        }
        catch (AmazonSimpleNotificationServiceException exception) when (IsPermanent(exception))
        {
            LogSmsRejected(logger, exception.ErrorCode);

            return Result.Failure(SmsErrors.Rejected);
        }
    }

    // E.164: '+', country code and subscriber number, 8 to 15 digits in all. Spaces, dashes, dots
    // and parentheses are dropped first ("+57 (300) 123-4567" -> "+573001234567").
    internal static string? NormalizePhoneNumber(string? phoneNumber)
    {
        if (string.IsNullOrWhiteSpace(phoneNumber))
        {
            return null;
        }

        string compact = string.Concat(phoneNumber.Where(character => character is not (' ' or '-' or '.' or '(' or ')')));

        return E164().IsMatch(compact) ? compact : null;
    }

    // A bad number or attribute, or missing IAM permissions: a retry would fail the same way.
    private static bool IsPermanent(AmazonSimpleNotificationServiceException exception) =>
        exception is InvalidParameterException
            or InvalidParameterValueException
            or AuthorizationErrorException;

    [GeneratedRegex(@"^\+[1-9][0-9]{7,14}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex E164();

    [LoggerMessage(Level = LogLevel.Information, Message = "SMS {MessageId} sent")]
    private static partial void LogSmsSent(ILogger logger, string messageId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SNS rejected an SMS: {ErrorCode}")]
    private static partial void LogSmsRejected(ILogger logger, string errorCode);
}
