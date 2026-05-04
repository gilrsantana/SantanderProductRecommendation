namespace SantanderProductRecommendation.Domain.Ingestion;

public record IngestionResult
{
    public Guid JobId { get; init; }
    public string Status { get; init; } = string.Empty;
    public int? EstimatedRecords { get; init; }
    public DateTime UploadedAt { get; init; }
}
