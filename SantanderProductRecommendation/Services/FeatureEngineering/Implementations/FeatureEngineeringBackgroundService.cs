using SantanderProductRecommendation.Domain.FeatureEngineering;
using SantanderProductRecommendation.Services.FeatureEngineering.Interfaces;

namespace SantanderProductRecommendation.Services.FeatureEngineering.Implementations;

public class FeatureEngineeringBackgroundService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<FeatureEngineeringBackgroundService> _logger;
    private readonly TimeSpan _checkInterval = TimeSpan.FromSeconds(10);

    public FeatureEngineeringBackgroundService(
        IServiceProvider serviceProvider,
        ILogger<FeatureEngineeringBackgroundService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Feature Engineering Background Service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var jobRepository = scope.ServiceProvider.GetRequiredService<IFeatureJobRepository>();
                var featureService = scope.ServiceProvider.GetRequiredService<IFeatureEngineeringService>();

                var queuedJobs = await GetQueuedJobsAsync(jobRepository, stoppingToken);

                foreach (var job in queuedJobs)
                {
                    _logger.LogInformation("Processing queued FeatureJob: {JobId}", job.JobId);

                    _ = Task.Run(() => featureService.ExecuteAsync(job.JobId, stoppingToken), stoppingToken);
                }

                await Task.Delay(_checkInterval, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in Feature Engineering Background Service");
                await Task.Delay(_checkInterval, stoppingToken);
            }
        }

        _logger.LogInformation("Feature Engineering Background Service stopped");
    }

    private async Task<List<FeatureJob>> GetQueuedJobsAsync(IFeatureJobRepository jobRepository, CancellationToken cancellationToken)
    {
        return await jobRepository.GetQueuedJobsAsync(cancellationToken);
    }
}