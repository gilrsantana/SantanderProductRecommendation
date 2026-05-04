using SantanderProductRecommendation.Domain.Ingestion;
using SantanderProductRecommendation.Services.Ingestion.Interfaces;

namespace SantanderProductRecommendation.Services.Ingestion.Implementations;

public class IngestionBackgroundService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<IngestionBackgroundService> _logger;
    private readonly TimeSpan _checkInterval = TimeSpan.FromSeconds(5);

    public IngestionBackgroundService(
        IServiceProvider serviceProvider,
        ILogger<IngestionBackgroundService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Ingestion Background Service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var jobRepository = scope.ServiceProvider.GetRequiredService<IJobRepository>();
                var ingestionService = scope.ServiceProvider.GetRequiredService<DataIngestionService>();

                // Buscar jobs em status 'queued'
                var queuedJobs = await GetQueuedJobsAsync(jobRepository, stoppingToken);

                foreach (var job in queuedJobs)
                {
                    _logger.LogInformation("Processing queued job: {JobId}", job.JobId);

                    // Executar processamento em background (não bloquear o loop)
                    _ = Task.Run(() => ingestionService.ExecuteAsync(job.JobId, stoppingToken), stoppingToken);
                }

                await Task.Delay(_checkInterval, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in Ingestion Background Service");
                await Task.Delay(_checkInterval, stoppingToken);
            }
        }

        _logger.LogInformation("Ingestion Background Service stopped");
    }

    private async Task<List<IngestionJob>> GetQueuedJobsAsync(IJobRepository jobRepository, CancellationToken cancellationToken)
    {
        return await jobRepository.GetQueuedJobsAsync(cancellationToken);
    }
}
