using Microsoft.AspNetCore.Mvc;
using SantanderProductRecommendation.Domain.FeatureEngineering;
using SantanderProductRecommendation.Services.FeatureEngineering.Interfaces;
using SantanderProductRecommendation.Shared.Handlers;

namespace SantanderProductRecommendation.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
public class FeatureEngineeringController : ControllerBase
{
    private readonly IFeatureEngineeringService _featureService;
    private readonly ILogger<FeatureEngineeringController> _logger;

    public FeatureEngineeringController(
        IFeatureEngineeringService featureService,
        ILogger<FeatureEngineeringController> logger)
    {
        _featureService = featureService;
        _logger = logger;
    }

    [HttpPost("generate-features")]
    public async Task<ActionResult<Result<Guid>>> GenerateFeatures([FromBody] FeatureGenerationRequest request)
    {
        try
        {
            var job = await _featureService.CreateJobAsync(request.StartDate, request.EndDate, request.BatchSize);
            return Ok(Result<Guid>.Success(job.JobId));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating Feature Engineering job");
            return BadRequest(Result<Guid>.Failure(new Error("FE001", ex.Message)));
        }
    }

    [HttpPost("generate-training-data")]
    public async Task<ActionResult<Result<Guid>>> GenerateTrainingData([FromBody] FeatureGenerationRequest request)
    {
        try
        {
            var job = await _featureService.CreateJobAsync(request.StartDate, request.EndDate, request.BatchSize, "TrainingData");
            return Ok(Result<Guid>.Success(job.JobId));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating training data job");
            return BadRequest(Result<Guid>.Failure(new Error("FE002", ex.Message)));
        }
    }

    [HttpGet("stats")]
    public async Task<ActionResult<Result<FeatureStats>>> GetStats()
    {
        try
        {
            var stats = await _featureService.GetStatsAsync();

            return Ok(Result<FeatureStats>.Success(stats));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting stats");
            return BadRequest(Result<FeatureStats>.Failure(new Error("FE003", ex.Message)));
        }
    }
}