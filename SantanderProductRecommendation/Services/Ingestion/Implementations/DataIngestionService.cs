using CsvHelper;
using Npgsql;
using SantanderProductRecommendation.Domain.Ingestion;
using SantanderProductRecommendation.Services.Ingestion.Interfaces;
using System.Globalization;

namespace SantanderProductRecommendation.Services.Ingestion.Implementations;

public class DataIngestionService
{
    private readonly IJobRepository _jobRepository;
    private readonly IFileStorageService _fileStorageService;
    private readonly string _connectionString;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DataIngestionService> _logger;

    public DataIngestionService(
        IJobRepository jobRepository,
        IFileStorageService fileStorageService,
        IConfiguration configuration,
        ILogger<DataIngestionService> logger)
    {
        _jobRepository = jobRepository;
        _fileStorageService = fileStorageService;
        _connectionString = configuration.GetConnectionString("PostgreSQL") ?? throw new ArgumentNullException("PostgreSQL connection string not configured");
        _configuration = configuration;
        _logger = logger;
    }

    public async Task ExecuteAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting data ingestion job: {JobId}", jobId);

        try
        {
            // 1. Obter job do repositório
            var job = await _jobRepository.GetByIdAsync(jobId, cancellationToken);
            if (job == null)
            {
                _logger.LogError("Job not found: {JobId}", jobId);
                return;
            }

            // 2. Atualizar status para Processing
            await _jobRepository.UpdateStatusAsync(jobId, JobStatus.Processing, cancellationToken);

            // 3. Obter caminho do arquivo
            var filePath = job.Metadata?["filePath"]?.ToString();
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                await _jobRepository.FailAsync(jobId, "File not found or inaccessible", cancellationToken);
                return;
            }

            // 4. Processar CSV e inserir no banco
            var batchSize = _configuration.GetValue<int>("Ingestion:BatchSize", 10000);
            var result = await ProcessCsvAndInsertAsync(filePath, jobId, batchSize, cancellationToken);

            // 5. Atualizar job como completado
            await _jobRepository.CompleteAsync(jobId, result.TotalRecords, result.FailedRecords, cancellationToken);

            // 6. Limpar arquivo temporário
            await _fileStorageService.DeleteAsync(filePath, cancellationToken);

            _logger.LogInformation("Data ingestion job completed: {JobId}, Total: {Total}, Failed: {Failed}", 
                jobId, result.TotalRecords, result.FailedRecords);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing data ingestion job: {JobId}", jobId);
            await _jobRepository.FailAsync(jobId, ex.Message, cancellationToken);
        }
    }

    private async Task<(int TotalRecords, int FailedRecords)> ProcessCsvAndInsertAsync(
        string filePath, 
        Guid jobId, 
        int batchSize, 
        CancellationToken cancellationToken)
    {
        var totalRecords = 0;
        var failedRecords = 0;
        var batch = new List<Dictionary<string, object?>>();
        var lineNumber = 0;

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        using var reader = new StreamReader(filePath);
        using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);

        await csv.ReadAsync();
        csv.ReadHeader();
        lineNumber++;

        var headers = csv.HeaderRecord ?? Array.Empty<string>();

        while (await csv.ReadAsync())
        {
            lineNumber++;
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var record = new Dictionary<string, object?>();

                foreach (var header in headers)
                {
                    var value = csv.GetField(header);
                    record[header] = ParseValue(header, value);
                }

                // Adicionar metadados de ingestão
                record["ingestion_job_id"] = jobId;
                record["ingested_at"] = DateTime.UtcNow;
                record["raw_line_number"] = lineNumber;

                batch.Add(record);
                totalRecords++;

                // Inserir em batch
                if (batch.Count >= batchSize)
                {
                    var inserted = await InsertBatchAsync(connection, batch, cancellationToken);
                    failedRecords += batch.Count - inserted;
                    batch.Clear();

                    // Atualizar progresso
                    await _jobRepository.UpdateProgressAsync(jobId, totalRecords, totalRecords, cancellationToken);
                    _logger.LogInformation("Progress: {Processed} records", totalRecords);
                }
            }
            catch (Exception ex)
            {
                failedRecords++;
                _logger.LogWarning(ex, "Error processing line {LineNumber} for job {JobId}. Raw data: {RawData}", lineNumber, jobId, csv.Parser.RawRecord);

                // Adicionar à DLQ
                await AddToDlqAsync(connection, jobId, lineNumber, csv.Parser.RawRecord, ex.Message, cancellationToken);
            }
        }

        // Inserir registros restantes
        if (batch.Any())
        {
            var inserted = await InsertBatchAsync(connection, batch, cancellationToken);
            failedRecords += batch.Count - inserted;
        }

        return (totalRecords, failedRecords);
    }

    private async Task<int> InsertBatchAsync(NpgsqlConnection connection, List<Dictionary<string, object?>> batch, CancellationToken cancellationToken)
    {
        if (!batch.Any()) return 0;

        const string query = @"
            INSERT INTO staging.customer_data_raw (
                fecha_dato, ncodpers, ind_empleado, pais_residencia, sexo, age,
                fecha_alta, ind_nuevo, antiguedad, indrel, ult_fec_cli_1t,
                indrel_1mes, tiprel_1mes, indresi, indext, conyuemp,
                canal_entrada, indfall, tipodom, cod_prov, nomprov,
                ind_actividad_cliente, renta, segmento,
                ind_ahor_fin_ult1, ind_aval_fin_ult1, ind_cco_fin_ult1,
                ind_cder_fin_ult1, ind_cno_fin_ult1, ind_ctju_fin_ult1, ind_ctma_fin_ult1,
                ind_ctop_fin_ult1, ind_ctpp_fin_ult1, ind_deco_fin_ult1, ind_deme_fin_ult1,
                ind_dela_fin_ult1, ind_ecue_fin_ult1, ind_fond_fin_ult1, ind_hip_fin_ult1,
                ind_plan_fin_ult1, ind_pres_fin_ult1, ind_reca_fin_ult1, ind_tjcr_fin_ult1,
                ind_valo_fin_ult1, ind_viv_fin_ult1, ind_nomina_ult1, ind_nom_pens_ult1,
                ind_recibo_ult1,
                ingestion_job_id, ingested_at, raw_line_number
            ) VALUES (
                @fecha_dato, @ncodpers, @ind_empleado, @pais_residencia, @sexo, @age,
                @fecha_alta, @ind_nuevo, @antiguedad, @indrel, @ult_fec_cli_1t,
                @indrel_1mes, @tiprel_1mes, @indresi, @indext, @conyuemp,
                @canal_entrada, @indfall, @tipodom, @cod_prov, @nomprov,
                @ind_actividad_cliente, @renta, @segmento,
                @ind_ahor_fin_ult1, @ind_aval_fin_ult1, @ind_cco_fin_ult1,
                @ind_cder_fin_ult1, @ind_cno_fin_ult1, @ind_ctju_fin_ult1, @ind_ctma_fin_ult1,
                @ind_ctop_fin_ult1, @ind_ctpp_fin_ult1, @ind_deco_fin_ult1, @ind_deme_fin_ult1,
                @ind_dela_fin_ult1, @ind_ecue_fin_ult1, @ind_fond_fin_ult1, @ind_hip_fin_ult1,
                @ind_plan_fin_ult1, @ind_pres_fin_ult1, @ind_reca_fin_ult1, @ind_tjcr_fin_ult1,
                @ind_valo_fin_ult1, @ind_viv_fin_ult1, @ind_nomina_ult1, @ind_nom_pens_ult1,
                @ind_recibo_ult1,
                @ingestion_job_id, @ingested_at, @raw_line_number
            )";

        var inserted = 0;

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            foreach (var record in batch)
            {
                await using var command = new NpgsqlCommand(query, connection, transaction);

                foreach (var kvp in record)
                {
                    if (kvp.Key == "ncodpers")
                    {
                        long.TryParse((string?)kvp.Value, out long ncodepers);
                        command.Parameters.AddWithValue($"@{kvp.Key}", ncodepers);
                    }
                    else if (kvp.Key == "indrel_1mes")
                    {
                        int.TryParse((string?)kvp.Value, out int indrel_1mes);
                        command.Parameters.AddWithValue($"@{kvp.Key}", indrel_1mes.ToString());
                    }
                    else
                    {
                        command.Parameters.AddWithValue($"@{kvp.Key}", kvp.Value ?? DBNull.Value);
                        
                    }
                }

                try
                {
                    await command.ExecuteNonQueryAsync(cancellationToken);
                }
                catch (Npgsql.PostgresException pgEx)
                {
                    // Log the specific Postgres error and the parameters that caused it
                    var paramValues = string.Join(", ", command.Parameters.Select(p => $"{p.ParameterName}={p.Value ?? "NULL"}"));
                    _logger.LogError(pgEx, "Postgres error during batch insert. SQLSTATE: {SqlState}, Message: {PgMessage}. Parameters: {Parameters}", 
                        pgEx.SqlState, pgEx.MessageText, paramValues);
                    throw; // Re-throw to ensure transaction rollback and job failure
                }
                catch (Exception ex)
                {
                    // Log other exceptions
                    var paramValues = string.Join(", ", command.Parameters.Select(p => $"{p.ParameterName}={p.Value ?? "NULL"}"));
                    _logger.LogError(ex, "Generic error during batch insert. Parameters: {Parameters}", paramValues);
                    throw; // Re-throw to ensure transaction rollback and job failure
                }
                inserted++;
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch(Exception ex)
        {
            _logger.LogError(ex, "Error inserting batch, rolling back transaction.");
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return inserted;
    }

    private async Task AddToDlqAsync(NpgsqlConnection connection, Guid jobId, int lineNumber, string? rawData, string errorMessage, CancellationToken cancellationToken)
    {
        const string query = @"
            INSERT INTO audit.ingestion_dlq (job_id, line_number, raw_data, error_message, error_category)
            VALUES (@job_id, @line_number, @raw_data, @error_message, @error_category)";

        await using var command = new NpgsqlCommand(query, connection);
        command.Parameters.AddWithValue("job_id", jobId);
        command.Parameters.AddWithValue("line_number", lineNumber);
        command.Parameters.AddWithValue("raw_data", rawData ?? string.Empty);
        command.Parameters.AddWithValue("error_message", errorMessage);
        command.Parameters.AddWithValue("error_category", "parsing_error");

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static object? ParseValue(string header, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        // Campos numéricos
        if (header == "age" || header == "antiguedad" || header == "indrel" || 
            header == "tipodom" || header == "cod_prov" || header == "ind_actividad_cliente" ||
            header == "conyuemp" || header == "ind_nuevo")
        {
            if (int.TryParse(value, out var intValue))
                return intValue;
            return null;
        }

        // Campos monetários
        if (header == "renta")
        {
            if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var decimalValue))
                return decimalValue;
            return null;
        }

        // Campos de data
        if (header == "fecha_dato" || header == "fecha_alta" || header == "ult_fec_cli_1t")
        {
            if (DateTime.TryParse(value, out var dateValue))
                return dateValue;
            return null;
        }

        // Campos booleanos (produtos)
        if (header.StartsWith("ind_") && header.EndsWith("_ult1"))
        {
            if (int.TryParse(value, out var boolValue))
                return boolValue;
            return null;
        }

        // Retornar como string por padrão
        return value;
    }
}
