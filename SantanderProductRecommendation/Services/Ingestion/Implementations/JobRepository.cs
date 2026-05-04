using Npgsql;
using SantanderProductRecommendation.Domain.Ingestion;
using SantanderProductRecommendation.Services.Ingestion.Interfaces;
using System.Text.Json;

namespace SantanderProductRecommendation.Services.Ingestion.Implementations;

public class JobRepository : IJobRepository
{
    private readonly string _connectionString;
    private readonly ILogger<JobRepository> _logger;

    public JobRepository(IConfiguration configuration, ILogger<JobRepository> logger)
    {
        _connectionString = configuration.GetConnectionString("PostgreSQL") ?? throw new ArgumentNullException("PostgreSQL connection string not configured");
        _logger = logger;
    }

    public async Task CreateAsync(IngestionJob job, CancellationToken cancellationToken = default)
    {
        const string query = @"
            INSERT INTO audit.ingestion_jobs (job_id, source, file_name, file_size_bytes, status, total_records, processed_records, failed_records, started_at, metadata)
            VALUES (@job_id, @source, @file_name, @file_size_bytes, @status, @total_records, @processed_records, @failed_records, @started_at, @metadata::jsonb)";

        try
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var command = new NpgsqlCommand(query, connection);
            command.Parameters.AddWithValue("job_id", job.JobId);
            command.Parameters.AddWithValue("source", job.Source);
            command.Parameters.AddWithValue("file_name", job.FileName);
            command.Parameters.AddWithValue("file_size_bytes", job.FileSizeBytes);
            command.Parameters.AddWithValue("status", job.Status.ToString().ToLower());
            command.Parameters.AddWithValue("total_records", job.TotalRecords.HasValue ? (object)job.TotalRecords.Value : DBNull.Value);
            command.Parameters.AddWithValue("processed_records", job.ProcessedRecords);
            command.Parameters.AddWithValue("failed_records", job.FailedRecords);
            command.Parameters.AddWithValue("started_at", job.StartedAt);
            command.Parameters.AddWithValue("metadata", job.Metadata != null ? JsonSerializer.Serialize(job.Metadata) : (object)DBNull.Value);

            await command.ExecuteNonQueryAsync(cancellationToken);

            _logger.LogInformation("Created ingestion job: {JobId}", job.JobId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating ingestion job: {JobId}", job.JobId);
            throw;
        }
    }

    public async Task<List<IngestionJob>> GetQueuedJobsAsync(CancellationToken cancellationToken = default)
    {
        const string query = @"
            SELECT job_id, source, file_name, file_size_bytes, status, total_records, processed_records, failed_records, started_at, completed_at, error_message, metadata
            FROM audit.ingestion_jobs
            WHERE status = 'queued'
            ORDER BY started_at ASC
            LIMIT 10";

        try
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var command = new NpgsqlCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            var jobs = new List<IngestionJob>();
            while (await reader.ReadAsync(cancellationToken))
            {
                jobs.Add(MapToJob(reader));
            }

            return jobs;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting queued jobs");
            throw;
        }
    }

    public async Task<IngestionJob?> GetByIdAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        const string query = @"
            SELECT job_id, source, file_name, file_size_bytes, status, total_records, processed_records, failed_records, started_at, completed_at, error_message, metadata
            FROM audit.ingestion_jobs
            WHERE job_id = @job_id";

        try
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var command = new NpgsqlCommand(query, connection);
            command.Parameters.AddWithValue("job_id", jobId);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            if (await reader.ReadAsync(cancellationToken))
            {
                return MapToJob(reader);
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting ingestion job: {JobId}", jobId);
            throw;
        }
    }

    public async Task UpdateProgressAsync(Guid jobId, int current, int total, CancellationToken cancellationToken = default)
    {
        const string query = @"
            UPDATE audit.ingestion_jobs
            SET processed_records = @processed_records,
                total_records = @total_records
            WHERE job_id = @job_id";

        try
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var command = new NpgsqlCommand(query, connection);
            command.Parameters.AddWithValue("job_id", jobId);
            command.Parameters.AddWithValue("processed_records", current);
            command.Parameters.AddWithValue("total_records", total);

            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating job progress: {JobId}", jobId);
            throw;
        }
    }

    public async Task CompleteAsync(Guid jobId, int totalRecords, int failedRecords, CancellationToken cancellationToken = default)
    {
        const string query = @"
            UPDATE audit.ingestion_jobs
            SET status = 'completed',
                total_records = @total_records,
                processed_records = @total_records,
                failed_records = @failed_records,
                completed_at = @completed_at
            WHERE job_id = @job_id";

        try
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var command = new NpgsqlCommand(query, connection);
            command.Parameters.AddWithValue("job_id", jobId);
            command.Parameters.AddWithValue("total_records", totalRecords);
            command.Parameters.AddWithValue("failed_records", failedRecords);
            command.Parameters.AddWithValue("completed_at", DateTime.UtcNow);

            await command.ExecuteNonQueryAsync(cancellationToken);

            _logger.LogInformation("Completed ingestion job: {JobId}", jobId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error completing ingestion job: {JobId}", jobId);
            throw;
        }
    }

    public async Task FailAsync(Guid jobId, string errorMessage, CancellationToken cancellationToken = default)
    {
        const string query = @"
            UPDATE audit.ingestion_jobs
            SET status = 'failed',
                error_message = @error_message,
                completed_at = @completed_at
            WHERE job_id = @job_id";

        try
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var command = new NpgsqlCommand(query, connection);
            command.Parameters.AddWithValue("job_id", jobId);
            command.Parameters.AddWithValue("error_message", errorMessage);
            command.Parameters.AddWithValue("completed_at", DateTime.UtcNow);

            await command.ExecuteNonQueryAsync(cancellationToken);

            _logger.LogError("Failed ingestion job: {JobId}, Error: {Error}", jobId, errorMessage);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error failing ingestion job: {JobId}", jobId);
            throw;
        }
    }

    public async Task UpdateStatusAsync(Guid jobId, JobStatus status, CancellationToken cancellationToken = default)
    {
        const string query = @"
            UPDATE audit.ingestion_jobs
            SET status = @status
            WHERE job_id = @job_id";

        try
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var command = new NpgsqlCommand(query, connection);
            command.Parameters.AddWithValue("job_id", jobId);
            command.Parameters.AddWithValue("status", status.ToString().ToLower());

            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating job status: {JobId}", jobId);
            throw;
        }
    }

    private static IngestionJob MapToJob(NpgsqlDataReader reader)
    {
        var job = new IngestionJob
        {
            JobId = reader.GetGuid(0),
            Source = reader.GetString(1),
            FileName = reader.GetString(2),
            FileSizeBytes = reader.GetInt64(3),
            Status = ParseStatus(reader.GetString(4)),
            TotalRecords = reader.IsDBNull(5) ? null : reader.GetInt32(5),
            ProcessedRecords = reader.GetInt32(6),
            FailedRecords = reader.GetInt32(7),
            StartedAt = reader.GetDateTime(8),
            CompletedAt = reader.IsDBNull(9) ? null : reader.GetDateTime(9),
            ErrorMessage = reader.IsDBNull(10) ? null : reader.GetString(10)
        };

        if (!reader.IsDBNull(11))
        {
            var metadataJson = reader.GetString(11);
            job.Metadata = JsonSerializer.Deserialize<Dictionary<string, object>>(metadataJson);
        }

        return job;
    }

    private static JobStatus ParseStatus(string status)
    {
        return status.ToLower() switch
        {
            "queued" => JobStatus.Queued,
            "processing" => JobStatus.Processing,
            "completed" => JobStatus.Completed,
            "failed" => JobStatus.Failed,
            _ => throw new ArgumentException($"Unknown job status: {status}")
        };
    }
}
