using System.Net.Mail;
using System.Text;
using Amazon.SimpleEmailV2;
using Amazon.SimpleEmailV2.Model;
using Evidentia.Common.Application.Notifications;
using Evidentia.Common.Domain;
using Evidentia.Common.Infrastructure.Aws;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Evidentia.Common.Infrastructure.Notifications;

// Amazon SES (API v2). Throttling, network and 5xx errors are thrown (after the SDK's own
// retries) so that Wolverine retries the message; only failures that a retry cannot fix come
// back as EmailErrors. Recipients and bodies are personal data: they are never logged.
internal sealed partial class SesEmailSender(
    IAmazonSimpleEmailServiceV2 ses,
    IOptionsMonitor<AwsOptions> options,
    ILogger<SesEmailSender> logger) : IEmailSender
{
    // SES rejects a message with more than 50 recipients.
    internal const int MaxRecipients = 50;

    private const string Charset = "UTF-8";

    public async Task<Result> SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(message.Subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(message.HtmlBody);

        AwsOptions.SesOptions settings = options.CurrentValue.Ses;

        if (string.IsNullOrWhiteSpace(settings.FromAddress))
        {
            return Result.Failure(EmailErrors.NotConfigured);
        }

        if (message.To.Count == 0 || message.To.Any(address => !MailAddress.TryCreate(address, out _)))
        {
            return Result.Failure(EmailErrors.InvalidRecipient);
        }

        if (message.To.Count > MaxRecipients)
        {
            return Result.Failure(EmailErrors.TooManyRecipients(MaxRecipients));
        }

        var request = new SendEmailRequest
        {
            FromEmailAddress = FormatSender(settings.FromName, settings.FromAddress),
            Destination = new Destination { ToAddresses = [.. message.To] },
            Content = new EmailContent
            {
                Simple = new Message
                {
                    Subject = Utf8(message.Subject),
                    Body = new Body
                    {
                        Html = Utf8(message.HtmlBody),
                        Text = message.TextBody is null ? null : Utf8(message.TextBody),
                    },
                },
            },
        };

        try
        {
            SendEmailResponse response = await ses.SendEmailAsync(request, cancellationToken);
            LogEmailSent(logger, response.MessageId, message.To.Count);

            return Result.Success();
        }
        catch (AmazonSimpleEmailServiceV2Exception exception) when (IsPermanent(exception))
        {
            LogEmailRejected(logger, exception.ErrorCode);

            return Result.Failure(EmailErrors.Rejected);
        }
    }

    // "Name <address>". SES requires a non-ASCII display name as an RFC 2047 encoded word.
    internal static string FormatSender(string name, string address)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return address;
        }

        string trimmed = name.Trim();

        if (trimmed.All(character => char.IsAscii(character) && !char.IsControl(character)))
        {
            string quoted = trimmed
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("\"", "\\\"", StringComparison.Ordinal);

            return $"\"{quoted}\" <{address}>";
        }

        return $"=?UTF-8?B?{Convert.ToBase64String(Encoding.UTF8.GetBytes(trimmed))}?= <{address}>";
    }

    // Rejected content or recipients, an unverified sender, a paused or suspended account, or a
    // malformed request: retrying the same message would fail the same way.
    private static bool IsPermanent(AmazonSimpleEmailServiceV2Exception exception) =>
        exception is MessageRejectedException
            or MailFromDomainNotVerifiedException
            or AccountSuspendedException
            or SendingPausedException
            or BadRequestException
            or NotFoundException;

    private static Content Utf8(string data) => new() { Data = data, Charset = Charset };

    [LoggerMessage(Level = LogLevel.Information, Message = "Email {MessageId} sent to {RecipientCount} recipient(s)")]
    private static partial void LogEmailSent(ILogger logger, string messageId, int recipientCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SES rejected an email: {ErrorCode}")]
    private static partial void LogEmailRejected(ILogger logger, string errorCode);
}
