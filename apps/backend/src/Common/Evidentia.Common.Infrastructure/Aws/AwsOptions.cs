namespace Evidentia.Common.Infrastructure.Aws;

// Section "Aws" of appsettings.{Environment}.json. AccessKey and SecretKey stay empty in every
// file: user secrets locally, environment variables (Aws__AccessKey) elsewhere. Both empty means
// the SDK's default credential chain (AWS_* variables, ~/.aws profile, IAM role).
public sealed class AwsOptions
{
    public const string SectionName = "Aws";

    public string Region { get; init; } = "us-east-1";

    public string AccessKey { get; init; } = string.Empty;

    public string SecretKey { get; init; } = string.Empty;

    public S3Options S3 { get; init; } = new();

    public SesOptions Ses { get; init; } = new();

    public SnsOptions Sns { get; init; } = new();

    public sealed class S3Options
    {
        // Required when Storage:Provider is S3 (startup fails otherwise).
        public string BucketName { get; init; } = string.Empty;

        // Key prefix, one per environment ("development", "production"), so environments can
        // share a bucket.
        public string Folder { get; init; } = string.Empty;
    }

    public sealed class SesOptions
    {
        // Must be an identity (address or domain) verified in SES. Empty: IEmailSender returns
        // Email.NotConfigured.
        public string FromAddress { get; init; } = string.Empty;

        public string FromName { get; init; } = "Evidentia";
    }

    public sealed class SnsOptions
    {
        // Alphanumeric sender id. Only some countries support it; empty uses SNS's default.
        public string SenderId { get; init; } = string.Empty;

        // "Transactional" (codes, alerts: delivery first) or "Promotional" (cheaper).
        public string SmsType { get; init; } = "Transactional";
    }
}
