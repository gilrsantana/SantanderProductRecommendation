namespace SantanderProductRecommendation.Domain.FeatureEngineering;

public class CustomerFeatureRecord
{
    public DateTime FechaDato { get; set; }
    public long Ncodpers { get; set; }

    public int? Age { get; set; }
    public string? Sexo { get; set; }
    public string? PaisResidencia { get; set; }
    public string? Segmento { get; set; }
    public string? IndEmpleado { get; set; }
    public int? IndActividadCliente { get; set; }
    public decimal? Renta { get; set; }
    public int? Antiguedad { get; set; }
    public int? CodProv { get; set; }
    public string? Nomprov { get; set; }

    public int? ProductsCountLag1 { get; set; }
    public int? ProductsCountLag2 { get; set; }
    public int? ProductsCountLag3 { get; set; }
    public decimal? ProductsTrendLag1_3 { get; set; }

    public int? CuentaCount { get; set; }
    public int? DepositoCount { get; set; }
    public int? InvestimentoCount { get; set; }
}

public class TrainingRecord
{
    public Guid RecordId { get; set; }
    public DateTime FechaDato { get; set; }
    public long Ncodpers { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public Dictionary<string, object> Features { get; set; } = new();
    public int Label { get; set; }
}