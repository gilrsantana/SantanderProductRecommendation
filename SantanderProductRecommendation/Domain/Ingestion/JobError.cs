namespace SantanderProductRecommendation.Domain.Ingestion;

public class JobError
{
    public int LineNumber { get; set; }
    public string? Field { get; set; }
    public string Error { get; set; } = string.Empty;
}
