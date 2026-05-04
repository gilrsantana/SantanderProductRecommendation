namespace SantanderProductRecommendation.Configuration;

public class IngestionOptions
{
    public string TempStoragePath { get; set; } = "/temp-uploads";
    public int MaxFileSizeMB { get; set; } = 500;
    public int BatchSize { get; set; } = 10000;
}
