using Evidentia.Common.Domain;

namespace Evidentia.Common.Application.Notifications;

// SMS through Amazon SNS. Same rules as IEmailSender: background handlers only, transient
// failures throw (Wolverine retries), permanent ones come back as a Result (SmsErrors).
public interface ISmsSender
{
    Task<Result> SendAsync(SmsMessage message, CancellationToken cancellationToken = default);
}
