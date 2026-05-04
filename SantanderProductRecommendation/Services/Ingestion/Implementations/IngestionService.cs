using Microsoft.AspNetCore.Http;
using SantanderProductRecommendation.Domain.Ingestion;
using SantanderProductRecommendation.Services.Ingestion.Interfaces;
using SantanderProductRecommendation.Shared.Handlers;
using System.IO.Compression;

namespace SantanderProductRecommendation.Services.Ingestion.Implementations;

public class IngestionService : IIngestionService
{
    private readonly IFileStorageService _fileStorageService;
    private readonly ICsvValidationService _csvValidationService;
    private readonly IJobRepository _jobRepository;
    private readonly IConfiguration _configuration;
    private readonly ILogger<IngestionService> _logger;

    public IngestionService(
        IFileStorageService fileStorageService,
        ICsvValidationService csvValidationService,
        IJobRepository jobRepository,
        IConfiguration configuration,
        ILogger<IngestionService> logger)
    {
        _fileStorageService = fileStorageService;
        _csvValidationService = csvValidationService;
        _jobRepository = jobRepository;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<Result<IngestionResult>> UploadFileAsync(IFormFile file, IngestionMetadata metadata, 
        CancellationToken cancellationToken = default)
    {
        if (file == null || file.Length == 0)
        {
            return Result<IngestionResult>.Failure(Error.NullValue);
        }

        var extension = Path.GetExtension(file.FileName).ToLower();
        if (extension != ".zip" && extension != ".csv")
        {
            return Result<IngestionResult>.Failure(new Error("Error.InvalidFileType", 
                "Only CSV and ZIP files are allowed"));
        }

        var maxFileSizeMB = _configuration.GetValue<int>("Ingestion:MaxFileSizeMB", 500);
        if (file.Length > maxFileSizeMB * 1024 * 1024)
        {
            return Result<IngestionResult>.Failure(new Error("Error.FileTooLarge", 
                $"File size exceeds maximum of {maxFileSizeMB}MB"));
        }

        _logger.LogInformation("Starting file upload: {FileName}, Size: {Size} bytes", file.FileName, file.Length);

        var jobId = Guid.NewGuid();
        string? filePath = null;

        try
        {
            if (extension == ".zip")
            {
                var result = await HandleZipUploadAsync(file, jobId, cancellationToken);
                if (!result.Success)
                {
                    return Result<IngestionResult>.Failure(new Error("Error.ZipExtraction", 
                        result.Error ?? "ZIP extraction failed"));
                }
                filePath = result.FilePath;
            }
            else
            {
                filePath = await _fileStorageService.SaveStreamAsync(file.OpenReadStream(), jobId.ToString(), file.FileName);
            }

            return await CreateIngestionJobAsync(jobId, 
                filePath, 
                file.FileName, 
                file.Length, 
                metadata.Source, 
                metadata.Type, 
                metadata.Description, 
                shouldDeleteFile: true, 
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during file upload");
            if (filePath != null)
            {
                await _fileStorageService.DeleteAsync(filePath, cancellationToken);
            }
            return Result<IngestionResult>.Failure(Error.InternalServerError);
        }
    }

    public async Task<Result<IngestionResult>> ProcessFileFromPathAsync(FilePathIngestionRequest request, 
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.FilePath))
        {
            return Result<IngestionResult>.Failure(new Error("Error.InvalidFilePath", 
                "File path is required"));
        }

        var filePath = request.FilePath;
        if (!File.Exists(filePath))
        {
            return Result<IngestionResult>.Failure(new Error("Error.FileNotFound", 
                $"File not found: {filePath}"));
        }

        var extension = Path.GetExtension(filePath).ToLower();
        if (extension != ".csv")
        {
            return Result<IngestionResult>.Failure(new Error("Error.InvalidFileType", "Only CSV files are allowed"));
        }

        _logger.LogInformation("Starting file processing from path: {FilePath}", filePath);

        var jobId = Guid.NewGuid();
        var fileInfo = new FileInfo(filePath);

        try
        {
            return await CreateIngestionJobAsync(jobId, 
                filePath, 
                Path.GetFileName(filePath), 
                fileInfo.Length, 
                request.Source, 
                request.Type, 
                request.Description, 
                shouldDeleteFile: false, 
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing file from path: {FilePath}", filePath);
            return Result<IngestionResult>.Failure(Error.InternalServerError);
        }
    }

    private async Task<Result<IngestionResult>> CreateIngestionJobAsync(
        Guid jobId,
        string filePath,
        string fileName,
        long fileSizeBytes,
        string source,
        string type,
        string? description,
        bool shouldDeleteFile,
        CancellationToken cancellationToken)
    {
        var schemaValidation = await _csvValidationService.ValidateSchemaAsync(filePath, cancellationToken);
        if (!schemaValidation.IsValid)
        {
            if (shouldDeleteFile)
            {
                await _fileStorageService.DeleteAsync(filePath, cancellationToken);
            }
            return Result<IngestionResult>.Failure(new ValidationError(
                schemaValidation.Errors.Select(e => new Error("Error.SchemaValidation", e)).ToArray()
            ));
        }

        var sampleValidation = await _csvValidationService.ValidateSampleAsync(filePath, cancellationToken: cancellationToken);
        if (!sampleValidation.IsValid)
        {
            if (shouldDeleteFile)
            {
                await _fileStorageService.DeleteAsync(filePath, cancellationToken);
            }
            return Result<IngestionResult>.Failure(new ValidationError(
                sampleValidation.Errors.Select(e => new Error("Error.SampleValidation", e)).ToArray()
            ));
        }

        var job = new IngestionJob
        {
            JobId = jobId,
            Source = source,
            FileName = fileName,
            FileSizeBytes = fileSizeBytes,
            Status = JobStatus.Queued,
            TotalRecords = sampleValidation.EstimatedRecords,
            ProcessedRecords = 0,
            FailedRecords = 0,
            StartedAt = DateTime.UtcNow,
            Metadata = new Dictionary<string, object>
            {
                { "type", type },
                { "description", description ?? string.Empty },
                { "filePath", filePath }
            }
        };

        await _jobRepository.CreateAsync(job, cancellationToken);

        _logger.LogInformation("Ingestion job created: {JobId}, File: {FileName}, Records: {EstimatedRecords}", 
            jobId, fileName, sampleValidation.EstimatedRecords);

        var ingestionResult = new IngestionResult
        {
            JobId = jobId,
            Status = "queued",
            EstimatedRecords = sampleValidation.EstimatedRecords,
            UploadedAt = DateTime.UtcNow
        };

        return Result<IngestionResult>.Success(ingestionResult);
    }

    public async Task<Result<JobStatusResult>> GetJobStatusAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        try
        {
            var job = await _jobRepository.GetByIdAsync(jobId, cancellationToken);
            if (job == null)
            {
                return Result<JobStatusResult>.Failure(Error.NotFound);
            }

            var progress = job.TotalRecords.HasValue
                ? new JobProgress { Current = job.ProcessedRecords, Total = job.TotalRecords.Value }
                : null;

            var metrics = new JobMetrics
            {
                RecordsProcessed = job.ProcessedRecords,
                RecordsFailed = job.FailedRecords,
                StartTime = job.StartedAt,
                EstimatedCompletion = CalculateEstimatedCompletion(job)
            };

            var jobStatusResult = new JobStatusResult
            {
                JobId = job.JobId,
                Status = job.Status.ToString().ToLower(),
                Progress = progress,
                Metrics = metrics,
                FileName = job.FileName,
                Source = job.Source,
                ErrorMessage = job.ErrorMessage
            };

            return Result<JobStatusResult>.Success(jobStatusResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting job status: {JobId}", jobId);
            return Result<JobStatusResult>.Failure(Error.InternalServerError);
        }
    }

    private async Task<ZipUploadResult> HandleZipUploadAsync(IFormFile file, Guid jobId, CancellationToken cancellationToken)
    {
        var zipFilePath = await _fileStorageService.SaveStreamAsync(file.OpenReadStream(), jobId.ToString(), file.FileName);
        _logger.LogInformation("ZIP file saved temporarily: {ZipFilePath}", zipFilePath);

        var extractDirectory = Path.Combine(Path.GetDirectoryName(zipFilePath) ?? string.Empty, "extracted");
        Directory.CreateDirectory(extractDirectory);
        _logger.LogInformation("Created extraction directory: {ExtractDirectory}", extractDirectory);

        ZipFile.ExtractToDirectory(zipFilePath, extractDirectory);
        _logger.LogInformation("ZIP file extracted to: {ExtractDirectory}", extractDirectory);

        var csvFiles = Directory.GetFiles(extractDirectory, "*.csv", SearchOption.AllDirectories);
        if (csvFiles.Length == 0)
        {
            await _fileStorageService.DeleteAsync(zipFilePath, cancellationToken);
            return new ZipUploadResult
            {
                Success = false,
                Error = "No CSV file found inside the ZIP archive"
            };
        }

        if (csvFiles.Length > 1)
        {
            await _fileStorageService.DeleteAsync(zipFilePath, cancellationToken);
            return new ZipUploadResult
            {
                Success = false,
                Error = "Multiple CSV files found inside the ZIP archive. Only one is allowed."
            };
        }

        var filePath = csvFiles[0];
        _logger.LogInformation("CSV file found inside ZIP: {CsvFilePath}", filePath);

        await _fileStorageService.DeleteAsync(zipFilePath, cancellationToken);

        return new ZipUploadResult
        {
            Success = true,
            FilePath = filePath
        };
    }

    private static DateTime? CalculateEstimatedCompletion(IngestionJob job)
    {
        if (job.Status == JobStatus.Completed || job.Status == JobStatus.Failed)
        {
            return job.CompletedAt;
        }

        if (job.TotalRecords.HasValue && job.ProcessedRecords > 0)
        {
            var elapsed = DateTime.UtcNow - job.StartedAt;
            var recordsPerSecond = job.ProcessedRecords / elapsed.TotalSeconds;
            var remainingRecords = job.TotalRecords.Value - job.ProcessedRecords;
            var remainingSeconds = remainingRecords / recordsPerSecond;
            return DateTime.UtcNow.AddSeconds(remainingSeconds);
        }

        return null;
    }
}
