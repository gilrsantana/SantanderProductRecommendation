namespace SantanderProductRecommendation.Domain.Ingestion;

public class JobMetrics
{
    public int RecordsProcessed { get; set; }
    public int RecordsFailed { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime? EstimatedCompletion { get; set; }
}
