namespace SantanderProductRecommendation.Domain.Ingestion;

public record JobStatusResult
{
    public Guid JobId { get; init; }
    public string Status { get; init; } = string.Empty;
    public JobProgress? Progress { get; init; }
    public JobMetrics? Metrics { get; init; }
    public string FileName { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public string? ErrorMessage { get; init; }
}
