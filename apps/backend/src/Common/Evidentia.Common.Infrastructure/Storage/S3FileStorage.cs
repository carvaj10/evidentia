using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Evidentia.Common.Application.Storage;
using Evidentia.Common.Infrastructure.Aws;
using Microsoft.Extensions.Options;

namespace Evidentia.Common.Infrastructure.Storage;

// Amazon S3 (Storage:Provider=S3). The object key is "{Aws:S3:Folder}/{relativePath}" inside
// Aws:S3:BucketName. The IAM policy needs s3:GetObject, s3:PutObject, s3:DeleteObject and
// s3:ListBucket - without ListBucket, S3 answers 403 instead of 404 for a missing file.
internal sealed class S3FileStorage(IAmazonS3 s3, IOptions<AwsOptions> options) : IFileStorage
{
    private readonly string _bucketName = options.Value.S3.BucketName;

    private readonly string _keyPrefix = options.Value.S3.Folder.Trim('/') is { Length: > 0 } folder
        ? $"{folder}/"
        : string.Empty;

    public async Task SaveAsync(string relativePath, Stream content, CancellationToken cancellationToken = default)
    {
        var request = new PutObjectRequest
        {
            BucketName = _bucketName,
            Key = ToKey(relativePath),
            InputStream = content,
            AutoCloseStream = false,
        };

        await s3.PutObjectAsync(request, cancellationToken);
    }

    public async Task<Stream?> OpenReadAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        string key = ToKey(relativePath);

        try
        {
            // The caller disposes the stream, which releases the HTTP response behind it.
            GetObjectResponse response = await s3.GetObjectAsync(_bucketName, key, cancellationToken);

            return response.ResponseStream;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<bool> ExistsAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        string key = ToKey(relativePath);

        try
        {
            await s3.GetObjectMetadataAsync(_bucketName, key, cancellationToken);

            return true;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    // S3 answers 204 for a key that does not exist, so deleting twice is fine.
    public async Task DeleteAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        await s3.DeleteObjectAsync(_bucketName, ToKey(relativePath), cancellationToken);
    }

    // Same contract as LocalFileStorage: a relative path of plain '/'-separated segments. "." and
    // ".." are rejected so a path built from user input can never reach another folder.
    internal string ToKey(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || relativePath.StartsWith('/'))
        {
            throw new ArgumentException("A relative storage path is required.", nameof(relativePath));
        }

        if (relativePath.Contains('\\', StringComparison.Ordinal)
            || relativePath.Split('/').Any(segment => segment.Length == 0 || segment is "." or ".."))
        {
            throw new ArgumentException("The storage path escapes the storage root.", nameof(relativePath));
        }

        return _keyPrefix + relativePath;
    }
}
