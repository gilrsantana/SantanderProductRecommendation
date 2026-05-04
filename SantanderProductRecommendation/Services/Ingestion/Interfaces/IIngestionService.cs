using Microsoft.AspNetCore.Http;
using SantanderProductRecommendation.Domain.Ingestion;
using SantanderProductRecommendation.Shared.Handlers;

namespace SantanderProductRecommendation.Services.Ingestion.Interfaces;

public interface IIngestionService
{
    Task<Result<IngestionResult>> UploadFileAsync(IFormFile file, IngestionMetadata metadata, CancellationToken cancellationToken = default);
    Task<Result<IngestionResult>> ProcessFileFromPathAsync(FilePathIngestionRequest request, CancellationToken cancellationToken = default);
    Task<Result<JobStatusResult>> GetJobStatusAsync(Guid jobId, CancellationToken cancellationToken = default);
}
