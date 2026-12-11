using Evidentia.Common.Application.Storage;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Evidentia.Common.Infrastructure.Storage;

// Local disk (Storage:Provider=Local, the default). document-engine reads the same volume.
// S3FileStorage is the Amazon S3 alternative.
internal sealed class LocalFileStorage(IOptions<StorageOptions> options, IHostEnvironment hostEnvironment) : IFileStorage
{
    // A relative RootPath is resolved against the content root (the API project folder when
    // running with `dotnet run`), not against whatever the current directory happens to be.
    private readonly string _rootPath = Path.GetFullPath(options.Value.RootPath, hostEnvironment.ContentRootPath);

    public async Task SaveAsync(string relativePath, Stream content, CancellationToken cancellationToken = default)
    {
        string fullPath = Resolve(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using FileStream file = File.Create(fullPath);
        await content.CopyToAsync(file, cancellationToken);
    }

    public Task<Stream?> OpenReadAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string fullPath = Resolve(relativePath);

        Stream? stream = File.Exists(fullPath) ? File.OpenRead(fullPath) : null;

        return Task.FromResult(stream);
    }

    public Task<bool> ExistsAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(File.Exists(Resolve(relativePath)));
    }

    public Task DeleteAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        File.Delete(Resolve(relativePath));

        return Task.CompletedTask;
    }

    // Rejects absolute paths and any "..", so a path built from user input can never escape the
    // storage root.
    private string Resolve(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
        {
            throw new ArgumentException("A relative storage path is required.", nameof(relativePath));
        }

        string fullPath = Path.GetFullPath(Path.Combine(_rootPath, relativePath));

        if (!fullPath.StartsWith(_rootPath + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException("The storage path escapes the storage root.", nameof(relativePath));
        }

        return fullPath;
    }
}
