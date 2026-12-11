using Evidentia.Common.Infrastructure.Storage;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Evidentia.Common.UnitTests.Storage;

public sealed class LocalFileStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"evidentia-storage-{Guid.NewGuid():N}");
    private readonly LocalFileStorage _storage;

    public LocalFileStorageTests()
    {
        IHostEnvironment hostEnvironment = Substitute.For<IHostEnvironment>();
        hostEnvironment.ContentRootPath.Returns(Path.GetTempPath());

        _storage = new LocalFileStorage(Options.Create(new StorageOptions { RootPath = _root }), hostEnvironment);
    }

    [Fact]
    public async Task SaveAsync_Should_StoreContentReadableAgain_WhenPathIsRelative()
    {
        // Arrange
        const string path = "cases/123/evidences/contract.txt";
        await using var content = new MemoryStream("hello"u8.ToArray());

        // Act
        await _storage.SaveAsync(path, content);

        // Assert
        await using Stream? stored = await _storage.OpenReadAsync(path);
        stored.ShouldNotBeNull();
        using var reader = new StreamReader(stored);
        (await reader.ReadToEndAsync()).ShouldBe("hello");
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("cases/../../outside.txt")]
    [InlineData("/etc/passwd")]
    public async Task SaveAsync_Should_Throw_WhenPathEscapesTheRoot(string path)
    {
        // Arrange
        await using var content = new MemoryStream([1]);

        // Act
        Func<Task> act = () => _storage.SaveAsync(path, content);

        // Assert
        await act.ShouldThrowAsync<ArgumentException>();
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
