using SantanderProductRecommendation.Domain.Ingestion;

namespace SantanderProductRecommendation.Services.Ingestion.Interfaces;

public interface ICsvValidationService
{
    Task<ValidationResult> ValidateSchemaAsync(string filePath, CancellationToken cancellationToken = default);
    Task<ValidationResult> ValidateSampleAsync(string filePath, int sampleSize = 100, CancellationToken cancellationToken = default);
}
