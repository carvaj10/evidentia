using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Evidentia.Common.Infrastructure.Aws;
using Evidentia.Common.Infrastructure.Storage;
using Microsoft.Extensions.Options;

namespace Evidentia.Common.UnitTests.Storage;

public sealed class S3FileStorageTests
{
    private const string Bucket = "evidentia-files";
    private const string Path = "cases/123/evidences/contract.pdf";

    private readonly IAmazonS3 _s3 = Substitute.For<IAmazonS3>();

    [Theory]
    [InlineData("development", "development/cases/123/evidences/contract.pdf")]
    [InlineData("/development/", "development/cases/123/evidences/contract.pdf")]
    [InlineData("", "cases/123/evidences/contract.pdf")]
    public async Task SaveAsync_Should_PutTheStreamUnderTheFolder_WithoutClosingIt(string folder, string expectedKey)
    {
        // Arrange
        S3FileStorage storage = CreateStorage(folder);
        await using var content = new MemoryStream("pdf"u8.ToArray());

        // Act
        await storage.SaveAsync(Path, content);

        // Assert
        await _s3.Received(1).PutObjectAsync(
            Arg.Is<PutObjectRequest>(request =>
                request.BucketName == Bucket
                && request.Key == expectedKey
                && request.InputStream == content
                && !request.AutoCloseStream),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OpenReadAsync_Should_ReturnTheObjectStream_WhenItExists()
    {
        // Arrange
        await using var body = new MemoryStream("pdf"u8.ToArray());
        _s3.GetObjectAsync(Bucket, $"development/{Path}", Arg.Any<CancellationToken>())
            .Returns(new GetObjectResponse { ResponseStream = body });
        S3FileStorage storage = CreateStorage();

        // Act
        await using Stream? stream = await storage.OpenReadAsync(Path);

        // Assert
        stream.ShouldBeSameAs(body);
    }

    [Fact]
    public async Task OpenReadAsync_Should_ReturnNull_WhenTheObjectDoesNotExist()
    {
        // Arrange
        _s3.GetObjectAsync(Bucket, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<GetObjectResponse>(_ => throw NotFound());
        S3FileStorage storage = CreateStorage();

        // Act
        Stream? stream = await storage.OpenReadAsync(Path);

        // Assert
        stream.ShouldBeNull();
    }

    [Fact]
    public async Task ExistsAsync_Should_ReflectWhetherS3FindsTheObject()
    {
        // Arrange
        _s3.GetObjectMetadataAsync(Bucket, $"development/{Path}", Arg.Any<CancellationToken>())
            .Returns(new GetObjectMetadataResponse());
        _s3.GetObjectMetadataAsync(Bucket, "development/missing.pdf", Arg.Any<CancellationToken>())
            .Returns<GetObjectMetadataResponse>(_ => throw NotFound());
        S3FileStorage storage = CreateStorage();

        // Act
        bool existing = await storage.ExistsAsync(Path);
        bool missing = await storage.ExistsAsync("missing.pdf");

        // Assert
        existing.ShouldBeTrue();
        missing.ShouldBeFalse();
    }

    [Fact]
    public async Task ExistsAsync_Should_Throw_WhenS3DeniesAccess()
    {
        // Arrange - a 403 is a configuration problem (IAM), never "the file is not there"
        _s3.GetObjectMetadataAsync(Bucket, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<GetObjectMetadataResponse>(_ => throw new AmazonS3Exception("Forbidden") { StatusCode = HttpStatusCode.Forbidden });
        S3FileStorage storage = CreateStorage();

        // Act & Assert
        await Should.ThrowAsync<AmazonS3Exception>(() => storage.ExistsAsync(Path));
    }

    [Fact]
    public async Task DeleteAsync_Should_DeleteTheKeyUnderTheFolder()
    {
        // Arrange
        S3FileStorage storage = CreateStorage();

        // Act
        await storage.DeleteAsync(Path);

        // Assert
        await _s3.Received(1).DeleteObjectAsync(Bucket, $"development/{Path}", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("/cases/123/file.pdf")]
    [InlineData("../other-environment/file.pdf")]
    [InlineData("cases/../../file.pdf")]
    [InlineData("cases//file.pdf")]
    [InlineData("cases/./file.pdf")]
    [InlineData("cases\\file.pdf")]
    public async Task SaveAsync_Should_RejectPathsOutsideTheFolder(string relativePath)
    {
        // Arrange
        S3FileStorage storage = CreateStorage();
        await using var content = new MemoryStream();

        // Act & Assert
        await Should.ThrowAsync<ArgumentException>(() => storage.SaveAsync(relativePath, content));
        await _s3.DidNotReceiveWithAnyArgs().PutObjectAsync(default!, default);
    }

    private S3FileStorage CreateStorage(string folder = "development") =>
        new(_s3, Options.Create(new AwsOptions { S3 = new AwsOptions.S3Options { BucketName = Bucket, Folder = folder } }));

    private static AmazonS3Exception NotFound() => new("Not Found") { StatusCode = HttpStatusCode.NotFound, ErrorCode = "NoSuchKey" };
}
