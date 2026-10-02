namespace ManuscriptRag.Domain.Interfaces.Services;

/// <summary>
/// Abstraction over the storage of source files (currently images).
/// Application depends on this abstraction; infrastructure provides the
/// concrete implementation (local filesystem, and in the future S3/Blob/MinIO).
/// </summary>
public interface IFileStorage
{
    /// <summary>Saves content and returns a storage reference (path/key).</summary>
    Task<string> SaveAsync(byte[] content, string originalFileName, string contentType, CancellationToken ct = default);

    /// <summary>Reads content by storage reference.</summary>
    Task<byte[]> GetAsync(string storageReference, CancellationToken ct = default);

    /// <summary>Deletes content by storage reference.</summary>
    Task DeleteAsync(string storageReference, CancellationToken ct = default);
}
