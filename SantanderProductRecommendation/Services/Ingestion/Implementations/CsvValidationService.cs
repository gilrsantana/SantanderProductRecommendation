using CsvHelper;
using SantanderProductRecommendation.Domain.Ingestion;
using SantanderProductRecommendation.Services.Ingestion.Interfaces;
using System.Globalization;

namespace SantanderProductRecommendation.Services.Ingestion.Implementations;

public class CsvValidationService : ICsvValidationService
{
    private readonly ILogger<CsvValidationService> _logger;

    // Headers obrigatórios do dataset Santander
    private static readonly string[] RequiredHeaders = new[]
    {
        "fecha_dato", "ncodpers", "ind_empleado", "pais_residencia", "sexo", "age",
        "fecha_alta", "ind_nuevo", "antiguedad", "indrel", "ult_fec_cli_1t",
        "indrel_1mes", "tiprel_1mes", "indresi", "indext", "conyuemp",
        "canal_entrada", "indfall", "tipodom", "cod_prov", "nomprov",
        "ind_actividad_cliente", "renta", "segmento"
    };

    // Headers de produtos (24 colunas)
    private static readonly string[] ProductHeaders = new[]
    {
        "ind_ahor_fin_ult1", "ind_aval_fin_ult1", "ind_cco_fin_ult1",
        "ind_cder_fin_ult1", "ind_cno_fin_ult1", "ind_ctju_fin_ult1", "ind_ctma_fin_ult1",
        "ind_ctop_fin_ult1", "ind_ctpp_fin_ult1", "ind_deco_fin_ult1", "ind_deme_fin_ult1",
        "ind_dela_fin_ult1", "ind_ecue_fin_ult1", "ind_fond_fin_ult1", "ind_hip_fin_ult1",
        "ind_plan_fin_ult1", "ind_pres_fin_ult1", "ind_reca_fin_ult1", "ind_tjcr_fin_ult1",
        "ind_valo_fin_ult1", "ind_viv_fin_ult1", "ind_nomina_ult1", "ind_nom_pens_ult1",
        "ind_recibo_ult1"
    };

    public CsvValidationService(ILogger<CsvValidationService> logger)
    {
        _logger = logger;
    }

    public async Task<ValidationResult> ValidateSchemaAsync(string filePath, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Validating CSV schema: {FilePath}", filePath);

        try
        {
            using var reader = new StreamReader(filePath);
            using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);

            await csv.ReadAsync();
            csv.ReadHeader();

            if (csv.HeaderRecord == null)
            {
                return ValidationResult.Failure("CSV file is empty or has no headers");
            }

            var headers = csv.HeaderRecord;
            var errors = new List<string>();
            var warnings = new List<string>();

            // Verificar headers obrigatórios
            foreach (var requiredHeader in RequiredHeaders)
            {
                if (!headers.Contains(requiredHeader))
                {
                    errors.Add($"Missing required header: {requiredHeader}");
                }
            }

            // Verificar headers de produtos
            foreach (var productHeader in ProductHeaders)
            {
                if (!headers.Contains(productHeader))
                {
                    errors.Add($"Missing product header: {productHeader}");
                }
            }

            // Verificar se há colunas extras (warning)
            var expectedHeaders = RequiredHeaders.Concat(ProductHeaders).ToHashSet();
            var extraHeaders = headers.Where(h => !expectedHeaders.Contains(h)).ToList();
            if (extraHeaders.Any())
            {
                warnings.Add($"Found {extraHeaders.Count} unexpected columns: {string.Join(", ", extraHeaders)}");
            }

            if (errors.Any())
            {
                _logger.LogWarning("Schema validation failed with {ErrorCount} errors", errors.Count);
                return new ValidationResult { IsValid = false, Errors = errors, Warnings = warnings };
            }

            _logger.LogInformation("Schema validation successful");
            return new ValidationResult { IsValid = true, Warnings = warnings };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating CSV schema");
            return ValidationResult.Failure($"Error reading CSV: {ex.Message}");
        }
    }

    public async Task<ValidationResult> ValidateSampleAsync(string filePath, int sampleSize = 100, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Validating CSV sample: {FilePath}, SampleSize: {SampleSize}", filePath, sampleSize);

        try
        {
            var recordCount = 0;
            var errors = new List<string>();

            using var reader = new StreamReader(filePath);
            using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);

            await csv.ReadAsync();
            csv.ReadHeader();

            while (await csv.ReadAsync() && recordCount < sampleSize)
            {
                recordCount++;

                // Validar campos críticos
                var fechaDato = csv.GetField("fecha_dato");
                var ncodpers = csv.GetField("ncodpers");
                var age = csv.GetField("age");

                if (string.IsNullOrWhiteSpace(fechaDato))
                {
                    errors.Add($"Row {recordCount}: fecha_dato is empty");
                }

                if (string.IsNullOrWhiteSpace(ncodpers))
                {
                    errors.Add($"Row {recordCount}: ncodpers is empty");
                }

                if (!string.IsNullOrWhiteSpace(age) && !int.TryParse(age, out _))
                {
                    errors.Add($"Row {recordCount}: age is not a valid integer");
                }
            }

            if (errors.Any())
            {
                _logger.LogWarning("Sample validation found {ErrorCount} errors in {RecordCount} records", errors.Count, recordCount);
                return new ValidationResult { IsValid = false, Errors = errors, EstimatedRecords = recordCount };
            }

            _logger.LogInformation("Sample validation successful. Records checked: {RecordCount}", recordCount);
            return ValidationResult.Success(recordCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating CSV sample");
            return ValidationResult.Failure($"Error reading CSV sample: {ex.Message}");
        }
    }
}
