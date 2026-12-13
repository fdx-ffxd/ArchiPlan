using ArchBudget.Application.Projects;

namespace ArchBudget.Infrastructure.Storage;

public sealed class LocalStudioLogoStorage : IStudioLogoStorage
{
    private readonly string _rootDirectory;

    public LocalStudioLogoStorage(string? rootDirectory = null)
    {
        _rootDirectory = string.IsNullOrWhiteSpace(rootDirectory)
            ? Path.Combine(Directory.GetCurrentDirectory(), "storage", "studio-logos")
            : rootDirectory;
    }

    public async Task<string> SaveLogoAsync(
        Guid tenantId,
        string fileName,
        string contentType,
        byte[] content,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        var extension = contentType.Trim().ToLowerInvariant() switch
        {
            "image/png" => ".png",
            "image/jpeg" => ".jpg",
            "image/svg+xml" => ".svg",
            _ => throw new ArgumentException("Tipo MIME de logotipo no soportado.", nameof(contentType))
        };

        var relativePath = Path.Combine(tenantId.ToString("N"), $"{Guid.NewGuid():N}{extension}");
        var fullPath = ResolveSafePath(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await File.WriteAllBytesAsync(fullPath, content, cancellationToken).ConfigureAwait(false);
        return relativePath;
    }

    public async Task<byte[]?> ReadLogoAsync(string storagePath, CancellationToken cancellationToken)
    {
        var fullPath = ResolveSafePath(storagePath);
        if (!File.Exists(fullPath))
        {
            return null;
        }

        return await File.ReadAllBytesAsync(fullPath, cancellationToken).ConfigureAwait(false);
    }

    public Task DeleteLogoAsync(string storagePath, CancellationToken cancellationToken)
    {
        var fullPath = ResolveSafePath(storagePath);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }

    private string ResolveSafePath(string relativePath)
    {
        var fullRoot = Path.GetFullPath(_rootDirectory);
        var rootWithSeparator = fullRoot.EndsWith(Path.DirectorySeparatorChar)
            ? fullRoot
            : fullRoot + Path.DirectorySeparatorChar;
        var combined = Path.GetFullPath(Path.Combine(fullRoot, relativePath));
        if (!combined.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Ruta de almacenamiento de logotipo fuera del directorio permitido.");
        }

        return combined;
    }
}
