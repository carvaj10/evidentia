using Evidentia.Common.Domain;

namespace Evidentia.Common.Application.Notifications;

// Transactional email through Amazon SES. Send from a background handler (IMessageScheduler),
// never inside an HTTP request: SES can take seconds, and a transient failure throws so that
// Wolverine retries the message. Permanent failures come back as a Result (EmailErrors).
public interface IEmailSender
{
    Task<Result> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
