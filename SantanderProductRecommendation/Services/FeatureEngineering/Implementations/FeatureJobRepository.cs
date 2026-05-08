using Npgsql;
using SantanderProductRecommendation.Domain.FeatureEngineering;
using SantanderProductRecommendation.Services.FeatureEngineering.Interfaces;

namespace SantanderProductRecommendation.Services.FeatureEngineering.Implementations;

public class FeatureJobRepository : IFeatureJobRepository
{
    private readonly string _connectionString;
    private readonly ILogger<FeatureJobRepository> _logger;

    public FeatureJobRepository(IConfiguration configuration, ILogger<FeatureJobRepository> logger)
    {
        _connectionString = configuration.GetConnectionString("PostgreSQL") 
                            ?? throw new ArgumentNullException(nameof(configuration));
        _logger = logger;
    }

    public async Task CreateAsync(FeatureJob job)
    {
        const string sql = @"
            INSERT INTO audit.feature_jobs 
                (
                    job_id, type, start_date, end_date, status, total_records, processed_records, failed_records, 
                    batch_size, current_month, started_at
                )
            VALUES 
                (
                    @job_id, @type, @start_date, @end_date, @status, @total_records, 0, 0, @batch_size, '', @started_at
                )";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = new NpgsqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("job_id", job.JobId);
        cmd.Parameters.AddWithValue("type", job.Type);
        cmd.Parameters.AddWithValue("start_date", job.StartDate);
        cmd.Parameters.AddWithValue("end_date", job.EndDate);
        cmd.Parameters.AddWithValue("status", job.Status.ToString());
        cmd.Parameters.AddWithValue("total_records", job.TotalRecords);
        cmd.Parameters.AddWithValue("batch_size", job.BatchSize);
        cmd.Parameters.AddWithValue("started_at", job.StartedAt);

        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<FeatureJob?> GetByIdAsync(Guid jobId)
    {
        const string sql = @"
            SELECT job_id, type, start_date, end_date, status, total_records, processed_records, failed_records, 
                   started_at, completed_at, error_message, batch_size, current_month 
              FROM audit.feature_jobs 
             WHERE job_id = @job_id";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = new NpgsqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("job_id", jobId);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return new FeatureJob
            {
                JobId = reader.GetGuid(0),
                Type = reader.GetString(1),
                StartDate = reader.GetDateTime(2),
                EndDate = reader.GetDateTime(3),
                Status = Enum.Parse<FeatureJobStatus>(reader.GetString(4)),
                TotalRecords = reader.IsDBNull(5) ? 0 : reader.GetInt32(5),
                ProcessedRecords = reader.IsDBNull(6) ? 0 : reader.GetInt32(6),
                FailedRecords = reader.IsDBNull(7) ? 0 : reader.GetInt32(7),
                StartedAt = reader.GetDateTime(8),
                CompletedAt = reader.IsDBNull(9) ? null : reader.GetDateTime(9),
                ErrorMessage = reader.IsDBNull(10) ? null : reader.GetString(10),
                BatchSize = reader.IsDBNull(11) ? 10000 : reader.GetInt32(11),
                CurrentMonth = reader.IsDBNull(12) ? string.Empty : reader.GetString(12)
            };
        }

        return null;
    }

    public async Task<List<FeatureJob>> GetQueuedJobsAsync(CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT job_id, type, start_date, end_date, status, total_records, processed_records, failed_records, 
                   started_at, completed_at, error_message, batch_size, current_month 
              FROM audit.feature_jobs 
             WHERE status = 'Queued'";

        var jobs = new List<FeatureJob>();
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = new NpgsqlCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync())
        {
            jobs.Add(new FeatureJob
            {
                JobId = reader.GetGuid(0),
                Type = reader.GetString(1),
                StartDate = reader.GetDateTime(2),
                EndDate = reader.GetDateTime(3),
                Status = Enum.Parse<FeatureJobStatus>(reader.GetString(4)),
                TotalRecords = reader.IsDBNull(5) ? 0 : reader.GetInt32(5),
                ProcessedRecords = reader.IsDBNull(6) ? 0 : reader.GetInt32(6),
                FailedRecords = reader.IsDBNull(7) ? 0 : reader.GetInt32(7),
                StartedAt = reader.GetDateTime(8),
                CompletedAt = reader.IsDBNull(9) ? null : reader.GetDateTime(9),
                ErrorMessage = reader.IsDBNull(10) ? null : reader.GetString(10),
                BatchSize = reader.IsDBNull(11) ? 10000 : reader.GetInt32(11),
                CurrentMonth = reader.IsDBNull(12) ? string.Empty : reader.GetString(12)
            });
        }

        return jobs;
    }

    public async Task UpdateStatusAsync(Guid jobId, FeatureJobStatus status)
    {
        const string sql = @"
            UPDATE audit.feature_jobs 
               SET status = @status 
             WHERE job_id = @job_id";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = new NpgsqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("job_id", jobId);
        cmd.Parameters.AddWithValue("status", status.ToString());
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task UpdateProgressAsync(Guid jobId, int processed, int failed, string? currentMonth = null)
    {
        var sql = @"
            UPDATE audit.feature_jobs 
               SET processed_records = @processed_records, 
                      failed_records = @failed_records";

        if (!string.IsNullOrEmpty(currentMonth))
            sql += ", current_month = @current_month";

        sql += " WHERE job_id = @job_id";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = new NpgsqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("job_id", jobId);
        cmd.Parameters.AddWithValue("processed_records", processed);
        cmd.Parameters.AddWithValue("failed_records", failed);
        if (!string.IsNullOrEmpty(currentMonth))
            cmd.Parameters.AddWithValue("current_month", currentMonth);

        await cmd.ExecuteNonQueryAsync();
    }

    public async Task CompleteAsync(Guid jobId, string? error = null)
    {
const string sql = @"
            UPDATE audit.feature_jobs 
               SET status = @status, 
                   completed_at = @completed_at, 
                   error_message = @error 
              WHERE job_id = @job_id";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = new NpgsqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("job_id", jobId);
        cmd.Parameters.AddWithValue("status", string.IsNullOrEmpty(error) 
            ? FeatureJobStatus.Completed.ToString() 
            : FeatureJobStatus.Failed.ToString());
        cmd.Parameters.AddWithValue("completed_at", DateTime.UtcNow);
        cmd.Parameters.AddWithValue("error", (object?)error ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
    }
}