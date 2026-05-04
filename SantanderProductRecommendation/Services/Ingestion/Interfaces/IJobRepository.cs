using SantanderProductRecommendation.Domain.Ingestion;

namespace SantanderProductRecommendation.Services.Ingestion.Interfaces;

public interface IJobRepository
{
    Task CreateAsync(IngestionJob job, CancellationToken cancellationToken = default);
    Task<IngestionJob?> GetByIdAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<List<IngestionJob>> GetQueuedJobsAsync(CancellationToken cancellationToken = default);
    Task UpdateProgressAsync(Guid jobId, int current, int total, CancellationToken cancellationToken = default);
    Task CompleteAsync(Guid jobId, int totalRecords, int failedRecords, CancellationToken cancellationToken = default);
    Task FailAsync(Guid jobId, string errorMessage, CancellationToken cancellationToken = default);
    Task UpdateStatusAsync(Guid jobId, JobStatus status, CancellationToken cancellationToken = default);
}
