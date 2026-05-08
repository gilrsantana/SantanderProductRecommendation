namespace SantanderProductRecommendation.Domain.FeatureEngineering;

public class FeatureGenerationRequest
{
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int BatchSize { get; set; } = 10000;
}

public class FeatureStats
{
    public int CustomerFeaturesCount { get; set; }
    public int TrainingDataCount { get; set; }
}