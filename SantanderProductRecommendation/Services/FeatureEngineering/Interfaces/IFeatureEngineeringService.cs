using SantanderProductRecommendation.Domain.FeatureEngineering;

namespace SantanderProductRecommendation.Services.FeatureEngineering.Interfaces;

public interface IFeatureEngineeringService
{
    Task<FeatureJob> CreateJobAsync(DateTime startDate, DateTime endDate, int batchSize = 10000, string jobType = "FeatureEngineering");
    Task ExecuteAsync(Guid jobId, CancellationToken cancellationToken);

    Task<FeatureStats> GetStatsAsync();

    Task GenerateLagFeaturesAsync(DateTime startDate, DateTime endDate, int batchSize = 10000, IProgress<FeatureJobProgress>? progress = null);
    Task GenerateTrainingDataAsync(DateTime startDate, DateTime endDate, int batchSize = 10000, IProgress<FeatureJobProgress>? progress = null);
}

public class FeatureJobProgress
{
    public int TotalRecords { get; set; }
    public int ProcessedRecords { get; set; }
    public string CurrentMonth { get; set; } = string.Empty;
    public double PercentComplete => TotalRecords > 0 ? (double)ProcessedRecords / TotalRecords * 100 : 0;
}