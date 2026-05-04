namespace SantanderProductRecommendation.Domain.Ingestion;

public record ZipUploadResult
{
    public bool Success { get; init; }
    public string? Error { get; init; }
    public string? FilePath { get; init; }
}