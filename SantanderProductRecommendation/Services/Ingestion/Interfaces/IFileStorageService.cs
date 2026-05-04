namespace SantanderProductRecommendation.Services.Ingestion.Interfaces;

public interface IFileStorageService
{
    Task<string> SaveStreamAsync(Stream stream, string jobId, string filename, CancellationToken cancellationToken = default);
    Task DeleteAsync(string path, CancellationToken cancellationToken = default);
}
