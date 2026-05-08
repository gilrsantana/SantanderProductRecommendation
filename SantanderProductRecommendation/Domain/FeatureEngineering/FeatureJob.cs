using System.ComponentModel.DataAnnotations.Schema;

namespace SantanderProductRecommendation.Domain.FeatureEngineering;

public enum FeatureJobStatus
{
    Queued,
    Processing,
    Completed,
    Failed,
    Paused
}

public class FeatureJob
{
    public Guid JobId { get; set; }
    public string Type { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public FeatureJobStatus Status { get; set; }
    public int TotalRecords { get; set; }
    public int ProcessedRecords { get; set; }
    public int FailedRecords { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? ErrorMessage { get; set; }
    public int BatchSize { get; set; }
    public string CurrentMonth { get; set; } = string.Empty;
}