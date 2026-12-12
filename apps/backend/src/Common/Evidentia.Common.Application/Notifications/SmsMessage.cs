namespace Evidentia.Common.Application.Notifications;

// PhoneNumber in international format with the country code: "+573001234567". Spaces, dashes,
// dots and parentheses are accepted and removed before sending.
public sealed record SmsMessage(string PhoneNumber, string Text);
