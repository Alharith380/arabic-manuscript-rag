using ManuscriptRag.Domain.Interfaces.Services;

namespace ManuscriptRag.Infrastructure.Storage;

public class LocalFileStorage : IFileStorage
{
    private readonly string _basePath;

    public LocalFileStorage(string basePath)
    {
        _basePath = basePath;

        if (!Directory.Exists(_basePath))
        {
            Directory.CreateDirectory(_basePath);
        }
    }

    public async Task<string> SaveAsync(
        byte[] content,
        string originalFileName,
        string contentType,
        CancellationToken ct)
    {
        var safeName = $"{Guid.NewGuid()}_{SanitizeFileName(originalFileName)}";
        var filePath = Path.Combine(_basePath, safeName);

        await File.WriteAllBytesAsync(filePath, content, ct);

        return safeName;
    }

    public async Task<byte[]> GetAsync(string storageReference, CancellationToken ct)
    {
        var filePath = Path.Combine(_basePath, storageReference);

        return await File.ReadAllBytesAsync(filePath, ct);
    }

    public Task DeleteAsync(string storageReference, CancellationToken ct)
    {
        var filePath = Path.Combine(_basePath, storageReference);

        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }

        return Task.CompletedTask;
    }

    private static string SanitizeFileName(string fileName)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var sanitized = new char[fileName.Length];

        for (var i = 0; i < fileName.Length; i++)
        {
            sanitized[i] = Array.IndexOf(invalidChars, fileName[i]) >= 0 ? '_' : fileName[i];
        }

        return new string(sanitized);
    }
}
