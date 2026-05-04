namespace SantanderProductRecommendation.Domain.Ingestion;

public class IngestionMetadata
{
    public string Source { get; set; } = "kaggle";
    public string Type { get; set; } = "train";
    public string? Description { get; set; }
}

public class FilePathIngestionRequest
{
    public string FilePath { get; set; } = string.Empty;
    public string Source { get; set; } = "local";
    public string Type { get; set; } = "train";
    public string? Description { get; set; }
}
