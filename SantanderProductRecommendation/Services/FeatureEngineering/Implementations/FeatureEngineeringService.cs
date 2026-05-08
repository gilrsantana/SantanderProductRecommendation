using Npgsql;
using SantanderProductRecommendation.Domain.FeatureEngineering;
using SantanderProductRecommendation.Services.FeatureEngineering.Interfaces;

namespace SantanderProductRecommendation.Services.FeatureEngineering.Implementations;

public class FeatureEngineeringService : IFeatureEngineeringService
{
    private readonly IFeatureJobRepository _jobRepository;
    private readonly IFeatureEngineeringRepository _featureRepository;
    private readonly IConfiguration _configuration;
    private readonly ILogger<FeatureEngineeringService> _logger;

    private static readonly string[] ProductColumns = new[]
    {
        "ind_ahor_fin_ult1", "ind_cco_fin_ult1", "ind_cno_fin_ult1", "ind_ctju_fin_ult1",
        "ind_ctma_fin_ult1", "ind_ctop_fin_ult1", "ind_ctpp_fin_ult1", "ind_ecue_fin_ult1",
        "ind_viv_fin_ult1", "ind_deco_fin_ult1", "ind_deme_fin_ult1", "ind_dela_fin_ult1",
        "ind_fond_fin_ult1", "ind_valo_fin_ult1", "ind_plan_fin_ult1", "ind_hip_fin_ult1",
        "ind_pres_fin_ult1", "ind_tjcr_fin_ult1", "ind_aval_fin_ult1", "ind_cder_fin_ult1",
        "ind_reca_fin_ult1", "ind_nomina_ult1", "ind_nom_pens_ult1", "ind_recibo_ult1"
    };

    public FeatureEngineeringService(
        IFeatureJobRepository jobRepository,
        IFeatureEngineeringRepository featureRepository,
        IConfiguration configuration,
        ILogger<FeatureEngineeringService> logger)
    {
        _jobRepository = jobRepository;
        _featureRepository = featureRepository;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<FeatureJob> CreateJobAsync(DateTime startDate, DateTime endDate, int batchSize = 10000, string jobType = "FeatureEngineering")
    {
        var job = new FeatureJob
        {
            JobId = Guid.NewGuid(),
            Type = jobType,
            StartDate = startDate,
            EndDate = endDate,
            Status = FeatureJobStatus.Queued,
            BatchSize = batchSize,
            StartedAt = DateTime.UtcNow
        };

        await _jobRepository.CreateAsync(job);
        _logger.LogInformation("Created {JobType} Job {JobId}", jobType, job.JobId);

        return job;
    }

    public async Task ExecuteAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var job = await _jobRepository.GetByIdAsync(jobId);

        if (job == null)
        {
            _logger.LogError("Job {JobId} not found", jobId);
            return;
        }

        try
        {
            await _jobRepository.UpdateStatusAsync(jobId, FeatureJobStatus.Processing);

            if (job.Type == "TrainingData")
            {
                await GenerateTrainingDataAsync(job.StartDate, job.EndDate, job.BatchSize, null);
            }
            else
            {
                await GenerateLagFeaturesAsync(job.StartDate, job.EndDate, job.BatchSize, null);
            }

            await _jobRepository.CompleteAsync(jobId);
            _logger.LogInformation("Job {JobId} completed", jobId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Job {JobId} failed", jobId);
            await _jobRepository.CompleteAsync(jobId, ex.Message);
        }
    }

    public async Task GenerateLagFeaturesAsync(DateTime startDate, DateTime endDate, int batchSize = 10000, IProgress<FeatureJobProgress>? progress = null)
    {
        _logger.LogInformation("Starting Feature Engineering from {StartDate} to {EndDate}", startDate, endDate);

        var currentDate = startDate;
        var totalProcessed = 0;

        while (currentDate <= endDate)
        {
            progress?.Report(new FeatureJobProgress { CurrentMonth = currentDate.ToString("yyyy-MM-dd") });
            _logger.LogInformation("Processing month: {Month}", currentDate.ToString("yyyy-MM-dd"));

            var totalRecords = await _featureRepository.GetStagingRecordCountAsync(currentDate);
            var offset = 0;
            var monthProcessed = 0;

            while (offset < totalRecords)
            {
                var records = await _featureRepository.GetStagingRecordsBatchAsync(currentDate, offset, batchSize);
                if (records.Count == 0) break;

                var processedRecords = await ProcessBatchAsync(records);
                monthProcessed += processedRecords;
                offset += batchSize;
                totalProcessed += processedRecords;

                var percent = (double)monthProcessed / totalRecords * 100;
                _logger.LogInformation("Month {Month}: {Percent:F1}%", currentDate.ToString("yyyy-MM-dd"), percent);

                progress?.Report(new FeatureJobProgress { TotalRecords = totalRecords, ProcessedRecords = monthProcessed });
            }

            currentDate = currentDate.AddMonths(1);
        }

        _logger.LogInformation("Feature Engineering completed. Total: {Total}", totalProcessed);
    }

    private async Task<int> ProcessBatchAsync(List<CustomerFeatureRecord> records)
    {
        if (records.Count == 0) return 0;
        var processedRecords = await CalculateLagFeaturesAsync(records);
        await _featureRepository.InsertCustomerFeaturesAsync(processedRecords);
        return records.Count;
    }

    private async Task<List<CustomerFeatureRecord>> CalculateLagFeaturesAsync(List<CustomerFeatureRecord> currentRecords)
    {
        var connectionString = _configuration.GetConnectionString("PostgreSQL") ?? throw new ArgumentNullException("PostgreSQL");
        var result = new List<CustomerFeatureRecord>();
        var ncodpersSet = currentRecords.Select(r => r.Ncodpers).ToList();

        var prevMonth = currentRecords.First().FechaDato.AddMonths(-1);
        var prev2Month = currentRecords.First().FechaDato.AddMonths(-2);
        var prev3Month = currentRecords.First().FechaDato.AddMonths(-3);

        const string sql = @"
            SELECT fecha_dato, ncodpers,
                   ind_ahor_fin_ult1, ind_cco_fin_ult1, ind_cno_fin_ult1, ind_ctju_fin_ult1,
                   ind_ctma_fin_ult1, ind_ctop_fin_ult1, ind_ctpp_fin_ult1, ind_ecue_fin_ult1,
                   ind_viv_fin_ult1, ind_deco_fin_ult1, ind_deme_fin_ult1, ind_dela_fin_ult1,
                   ind_fond_fin_ult1, ind_valo_fin_ult1, ind_plan_fin_ult1, ind_hip_fin_ult1
            FROM staging.customer_data_raw
            WHERE fecha_dato IN (@prev3, @prev2, @prev1) AND ncodpers = ANY(@ncodpers)";

        var batchData = new Dictionary<DateTime, Dictionary<long, (int cuenta, int deposito, int investimento)>>();

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        var cmd = new NpgsqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("prev3", prev3Month);
        cmd.Parameters.AddWithValue("prev2", prev2Month);
        cmd.Parameters.AddWithValue("prev1", prevMonth);
        cmd.Parameters.AddWithValue("ncodpers", ncodpersSet.ToArray());

        try
        {
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var fechaDato = reader.GetDateTime(0);
                var ncodpers = reader.GetInt64(1);
                var cuenta = (reader.GetInt32(2) == 1 ? 1 : 0) + (reader.GetInt32(3) == 1 ? 1 : 0) + (reader.GetInt32(4) == 1 ? 1 : 0) + (reader.GetInt32(5) == 1 ? 1 : 0) + (reader.GetInt32(6) == 1 ? 1 : 0) + (reader.GetInt32(7) == 1 ? 1 : 0) + (reader.GetInt32(8) == 1 ? 1 : 0);
                var deposito = (reader.GetInt32(10) == 1 ? 1 : 0) + (reader.GetInt32(11) == 1 ? 1 : 0) + (reader.GetInt32(12) == 1 ? 1 : 0);
                var investimento = (reader.GetInt32(13) == 1 ? 1 : 0) + (reader.GetInt32(14) == 1 ? 1 : 0) + (reader.GetInt32(15) == 1 ? 1 : 0);

                if (!batchData.ContainsKey(fechaDato))
                    batchData[fechaDato] = new Dictionary<long, (int, int, int)>();
                batchData[fechaDato][ncodpers] = (cuenta, deposito, investimento);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching lag data");
        }

        foreach (var record in currentRecords)
        {
            if (batchData.TryGetValue(prevMonth, out var prev1) && prev1.TryGetValue(record.Ncodpers, out var p1))
            {
                record.ProductsCountLag1 = p1.cuenta + p1.deposito + p1.investimento;
                record.CuentaCount = p1.cuenta;
                record.DepositoCount = p1.deposito;
                record.InvestimentoCount = p1.investimento;
            }
            if (batchData.TryGetValue(prev2Month, out var prev2) && prev2.TryGetValue(record.Ncodpers, out var p2))
                record.ProductsCountLag2 = p2.cuenta + p2.deposito + p2.investimento;
            if (batchData.TryGetValue(prev3Month, out var prev3) && prev3.TryGetValue(record.Ncodpers, out var p3))
                record.ProductsCountLag3 = p3.cuenta + p3.deposito + p3.investimento;
            result.Add(record);
        }

        return result;
    }

    public async Task GenerateTrainingDataAsync(DateTime startDate, DateTime endDate, int batchSize = 10000, IProgress<FeatureJobProgress>? progress = null)
    {
        _logger.LogInformation("Generating training data from {StartDate} to {EndDate}", startDate, endDate);

        var currentDate = startDate;
        while (currentDate <= endDate)
        {
            var trainingRecords = new List<TrainingRecord>();
            var currentMonthRecords = await _featureRepository.GetStagingRecordsBatchAsync(currentDate, 0, batchSize);

            foreach (var record in currentMonthRecords)
            {
                foreach (var productCode in ProductColumns)
                {
                    trainingRecords.Add(new TrainingRecord
                    {
                        RecordId = Guid.NewGuid(),
                        FechaDato = record.FechaDato,
                        Ncodpers = record.Ncodpers,
                        ProductCode = productCode,
                        Features = new Dictionary<string, object>
                        {
                            ["age"] = record.Age ?? 0,
                            ["sexo"] = record.Sexo ?? "",
                            ["segmento"] = record.Segmento ?? "",
                            ["ind_actividad_cliente"] = record.IndActividadCliente ?? 0,
                            ["renta"] = record.Renta ?? 0,
                            ["products_count_lag1"] = record.ProductsCountLag1 ?? 0,
                            ["products_trend_lag1_3"] = record.ProductsTrendLag1_3 ?? 0
                        },
                        Label = 0
                    });
                }
            }

            if (trainingRecords.Count > 0)
                await _featureRepository.InsertTrainingDataAsync(trainingRecords);

            currentDate = currentDate.AddMonths(1);
        }
    }

    public async Task<FeatureStats> GetStatsAsync()
    {
        var customerFeaturesCount = await _featureRepository.GetCustomerFeaturesCountAsync();
        var trainingDataCount = await _featureRepository.GetTrainingDataCountAsync();

        return new FeatureStats
        {
            CustomerFeaturesCount = customerFeaturesCount,
            TrainingDataCount = trainingDataCount
        };
    }
}