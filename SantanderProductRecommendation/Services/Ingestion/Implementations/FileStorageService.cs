using SantanderProductRecommendation.Services.Ingestion.Interfaces;

namespace SantanderProductRecommendation.Services.Ingestion.Implementations;

public class FileStorageService : IFileStorageService
{
    private readonly string _tempStoragePath;
    private readonly ILogger<FileStorageService> _logger;

    public FileStorageService(IConfiguration configuration, ILogger<FileStorageService> logger)
    {
        _tempStoragePath = configuration["Ingestion:TempStoragePath"] 
                           ?? Path.Combine(AppContext.BaseDirectory, "App_Data", "temp-uploads");
        _logger = logger;

        if (!Directory.Exists(_tempStoragePath))
        {
            Directory.CreateDirectory(_tempStoragePath);
            _logger.LogInformation("Created temp storage directory: {Path}", _tempStoragePath);
        }
    }

    public async Task<string> SaveStreamAsync(Stream stream, string jobId, string filename, CancellationToken cancellationToken = default)
    {
        var jobDirectory = Path.Combine(_tempStoragePath, jobId);
        Directory.CreateDirectory(jobDirectory);

        var filePath = Path.Combine(jobDirectory, filename);

        _logger.LogInformation("Saving file to: {FilePath}", filePath);

        using var fileStream = File.Create(filePath);
        await stream.CopyToAsync(fileStream, cancellationToken);

        _logger.LogInformation("File saved successfully. Size: {Size} bytes", fileStream.Length);

        return filePath;
    }

    public Task DeleteAsync(string path, CancellationToken cancellationToken = default)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
                _logger.LogInformation("Deleted file: {Path}", path);
            }

            // Tentar deletar o diretório do job se estiver vazio
            var directory = Path.GetDirectoryName(path);
            if (directory != null && Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
            {
                Directory.Delete(directory);
                _logger.LogInformation("Deleted empty job directory: {Directory}", directory);
            }

            return Task.CompletedTask;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting file: {Path}", path);
            return Task.CompletedTask;
        }
    }
}
