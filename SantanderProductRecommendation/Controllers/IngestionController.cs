using Microsoft.AspNetCore.Mvc;
using SantanderProductRecommendation.Controllers.Base;
using SantanderProductRecommendation.Domain.Ingestion;
using SantanderProductRecommendation.Services.Ingestion.Interfaces;

namespace SantanderProductRecommendation.Controllers;

[ApiController]
[Route("api/v1/data-ingestion")]
public class IngestionController : BaseApiController
{
    private readonly IIngestionService _ingestionService;
    private readonly ILogger<IngestionController> _logger;

    public IngestionController(
        IIngestionService ingestionService,
        ILogger<IngestionController> logger)
    {
        _ingestionService = ingestionService;
        _logger = logger;
    }

    [HttpPost("upload")]
    [RequestSizeLimit(2000 * 1024 * 1024)]
    public async Task<IActionResult> Upload(IFormFile file, [FromForm] IngestionMetadata metadata)
    {
        _logger.LogInformation("Upload request received for file: {FileName}", file?.FileName);

        var result = await _ingestionService.UploadFileAsync(file, metadata);

        if (result.IsFailure)
            return HandleFailure(result);

        return Accepted(new
        {
            jobId = result.Value.JobId,
            status = result.Value.Status,
            estimatedRecords = result.Value.EstimatedRecords,
            uploadedAt = result.Value.UploadedAt
        });
    }

    [HttpPost("upload/path")]
    public async Task<IActionResult> UploadFromPath([FromBody] FilePathIngestionRequest request)
    {
        _logger.LogInformation("Upload from path request received for file: {FilePath}", request?.FilePath);

        var result = await _ingestionService.ProcessFileFromPathAsync(request);

        if (result.IsFailure)
            return HandleFailure(result);

        return Accepted(new
        {
            jobId = result.Value.JobId,
            status = result.Value.Status,
            estimatedRecords = result.Value.EstimatedRecords,
            uploadedAt = result.Value.UploadedAt
        });
    }

    [HttpGet("jobs/{jobId:guid}")]
    public async Task<IActionResult> GetJobStatus(Guid jobId)
    {
        _logger.LogInformation("Status request received for job: {JobId}", jobId);

        var result = await _ingestionService.GetJobStatusAsync(jobId);

        if (result.IsFailure)
            return HandleFailure(result);

        return Ok(new
        {
            jobId = result.Value.JobId,
            status = result.Value.Status,
            progress = result.Value.Progress,
            metrics = result.Value.Metrics,
            fileName = result.Value.FileName,
            source = result.Value.Source,
            errorMessage = result.Value.ErrorMessage
        });
    }
}
