using SantanderProductRecommendation.Domain.FeatureEngineering;

namespace SantanderProductRecommendation.Services.FeatureEngineering.Interfaces;

public interface IFeatureJobRepository
{
    Task CreateAsync(FeatureJob job);
    Task<FeatureJob?> GetByIdAsync(Guid jobId);
    Task<List<FeatureJob>> GetQueuedJobsAsync(CancellationToken cancellationToken);
    Task UpdateStatusAsync(Guid jobId, FeatureJobStatus status);
    Task UpdateProgressAsync(Guid jobId, int processed, int failed, string? currentMonth = null);
    Task CompleteAsync(Guid jobId, string? error = null);
}

public interface IFeatureEngineeringRepository
{
    Task<int> GetStagingRecordCountAsync(DateTime fechaDato);
    Task<List<CustomerFeatureRecord>> GetStagingRecordsBatchAsync(DateTime fechaDato, int offset, int batchSize);
    Task InsertCustomerFeaturesAsync(List<CustomerFeatureRecord> records);
    Task InsertTrainingDataAsync(List<TrainingRecord> records);
    Task<int> GetCustomerFeaturesCountAsync();
    Task<int> GetTrainingDataCountAsync();
}