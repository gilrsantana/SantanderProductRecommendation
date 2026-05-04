namespace SantanderProductRecommendation.Domain.Ingestion;

public class ValidationResult
{
    public bool IsValid { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public int? EstimatedRecords { get; set; }

    public static ValidationResult Success(int? estimatedRecords = null)
    {
        return new ValidationResult
        {
            IsValid = true,
            EstimatedRecords = estimatedRecords
        };
    }

    public static ValidationResult Failure(params string[] errors)
    {
        return new ValidationResult
        {
            IsValid = false,
            Errors = errors.ToList()
        };
    }
}
