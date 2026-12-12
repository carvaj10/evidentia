namespace Evidentia.Common.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    // Local by default: document-engine reads the evidence files from the same volume. S3 needs
    // Aws:S3:BucketName, and document-engine reading from S3 too.
    public StorageProvider Provider { get; init; } = StorageProvider.Local;

    // Root folder of the Local provider. Mounted from infrastructure/storage in docker-compose
    // (STORAGE_PATH -> Storage__RootPath).
    public string RootPath { get; init; } = "storage";
}

public enum StorageProvider
{
    Local,
    S3,
}
