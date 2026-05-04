namespace SantanderProductRecommendation.Domain.Ingestion;

public enum JobStatus
{
    Queued,
    Processing,
    Completed,
    Failed
}

public class IngestionJob
{
    public Guid JobId { get; set; }
    public string Source { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public JobStatus Status { get; set; }
    public int? TotalRecords { get; set; }
    public int ProcessedRecords { get; set; }
    public int FailedRecords { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? ErrorMessage { get; set; }
    public Dictionary<string, object>? Metadata { get; set; }
}
