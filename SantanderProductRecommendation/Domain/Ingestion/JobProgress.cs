namespace SantanderProductRecommendation.Domain.Ingestion;

public class JobProgress
{
    public int Current { get; set; }
    public int Total { get; set; }
    public double Percentage => Total > 0 ? (double)Current / Total * 100 : 0;
}
