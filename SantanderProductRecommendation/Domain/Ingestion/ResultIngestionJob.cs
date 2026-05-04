namespace SantanderProductRecommendation.Domain.Ingestion;

public record ResultIngestionJob(
    Guid Jobid,
    string Status,
    int? EstimatedRecords,
    DateTime UploadedAt);
