using Npgsql;
using SantanderProductRecommendation.Domain.FeatureEngineering;
using SantanderProductRecommendation.Services.FeatureEngineering.Interfaces;

namespace SantanderProductRecommendation.Services.FeatureEngineering.Implementations;

public class FeatureEngineeringRepository : IFeatureEngineeringRepository
{
    private readonly string _connectionString;
    private readonly ILogger<FeatureEngineeringRepository> _logger;

    public FeatureEngineeringRepository(IConfiguration configuration, ILogger<FeatureEngineeringRepository> logger)
    {
        _connectionString = configuration.GetConnectionString("PostgreSQL") ?? throw new ArgumentNullException(nameof(configuration));
        _logger = logger;
    }

    public async Task<int> GetStagingRecordCountAsync(DateTime fechaDato)
    {
        const string sql = "SELECT COUNT(*) FROM staging.customer_data_raw WHERE fecha_dato = @fechaDato";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = new NpgsqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("fechaDato", fechaDato);
        var result = await cmd.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task<List<CustomerFeatureRecord>> GetStagingRecordsBatchAsync(DateTime fechaDato, int offset, int batchSize)
    {
        const string sql = @"
            SELECT fecha_dato, ncodpers, age, sexo, pais_residencia, segmento,
                   ind_empleado, ind_actividad_cliente, renta, antiguedad, cod_prov, nomprov,
                   ind_cco_fin_ult1, ind_fond_fin_ult1, ind_tjcr_fin_ult1,
                   ind_ahor_fin_ult1, ind_ctop_fin_ult1, ind_deco_fin_ult1, ind_hip_fin_ult1, ind_pres_fin_ult1
            FROM staging.customer_data_raw
            WHERE fecha_dato = @fechaDato
            ORDER BY ncodpers
            LIMIT @batchSize OFFSET @offset";

        var records = new List<CustomerFeatureRecord>();

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = new NpgsqlCommand(sql, connection);
        cmd.Parameters.AddWithValue("fechaDato", fechaDato);
        cmd.Parameters.AddWithValue("batchSize", batchSize);
        cmd.Parameters.AddWithValue("offset", offset);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var record = new CustomerFeatureRecord
            {
                FechaDato = reader.GetDateTime(0),
                Ncodpers = reader.GetInt64(1),
                Age = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                Sexo = reader.IsDBNull(3) ? null : reader.GetString(3),
                PaisResidencia = reader.IsDBNull(4) ? null : reader.GetString(4),
                Segmento = reader.IsDBNull(5) ? null : reader.GetString(5),
                IndEmpleado = reader.IsDBNull(6) ? null : reader.GetString(6),
                IndActividadCliente = reader.IsDBNull(7) ? null : reader.GetInt32(7),
                Renta = reader.IsDBNull(8) ? null : reader.GetDecimal(8),
                Antiguedad = reader.IsDBNull(9) ? null : reader.GetInt32(9),
                CodProv = reader.IsDBNull(10) ? null : reader.GetInt32(10),
                Nomprov = reader.IsDBNull(11) ? null : reader.GetString(11)
            };

            records.Add(record);
        }

        return records;
    }

    public async Task InsertCustomerFeaturesAsync(List<CustomerFeatureRecord> records)
    {
        if (records.Count == 0) return;

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();

        foreach (var record in records)
        {
            const string sql = @"
                INSERT INTO production.customer_features
                (fecha_dato, ncodpers, age, sexo, pais_residencia, segmento, ind_empleado,
                 ind_actividad_cliente, renta, antiguedad, cod_prov, nomprov,
                 products_count_lag1, products_count_lag2, products_count_lag3, products_trend_lag1_3,
                 cuenta_count, deposito_count, investimento_count)
                VALUES (@fechaDato, @ncodpers, @age, @sexo, @paisResidencia, @segmento, @indEmpleado,
                        @indActividadCliente, @renta, @antiguedad, @codProv, @nomprov,
                        @productsCountLag1, @productsCountLag2, @productsCountLag3, @productsTrendLag1_3,
                        @cuentaCount, @depositoCount, @investimentoCount)
                ON CONFLICT (fecha_dato, ncodpers) DO NOTHING";

            await using var cmd = new NpgsqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("fechaDato", record.FechaDato);
            cmd.Parameters.AddWithValue("ncodpers", record.Ncodpers);
            cmd.Parameters.AddWithValue("age", (object?)record.Age ?? DBNull.Value);
            cmd.Parameters.AddWithValue("sexo", (object?)record.Sexo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("paisResidencia", (object?)record.PaisResidencia ?? DBNull.Value);
            cmd.Parameters.AddWithValue("segmento", (object?)record.Segmento ?? DBNull.Value);
            cmd.Parameters.AddWithValue("indEmpleado", (object?)record.IndEmpleado ?? DBNull.Value);
            cmd.Parameters.AddWithValue("indActividadCliente", (object?)record.IndActividadCliente ?? DBNull.Value);
            cmd.Parameters.AddWithValue("renta", (object?)record.Renta ?? DBNull.Value);
            cmd.Parameters.AddWithValue("antiguedad", (object?)record.Antiguedad ?? DBNull.Value);
            cmd.Parameters.AddWithValue("codProv", (object?)record.CodProv ?? DBNull.Value);
            cmd.Parameters.AddWithValue("nomprov", (object?)record.Nomprov ?? DBNull.Value);
            cmd.Parameters.AddWithValue("productsCountLag1", (object?)record.ProductsCountLag1 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("productsCountLag2", (object?)record.ProductsCountLag2 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("productsCountLag3", (object?)record.ProductsCountLag3 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("productsTrendLag1_3", (object?)record.ProductsTrendLag1_3 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("cuentaCount", (object?)record.CuentaCount ?? DBNull.Value);
            cmd.Parameters.AddWithValue("depositoCount", (object?)record.DepositoCount ?? DBNull.Value);
            cmd.Parameters.AddWithValue("investimentoCount", (object?)record.InvestimentoCount ?? DBNull.Value);

            await cmd.ExecuteNonQueryAsync();
        }
    }

    public async Task InsertTrainingDataAsync(List<TrainingRecord> records)
    {
        if (records.Count == 0) return;

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();

        foreach (var record in records)
        {
            const string sql = @"
                INSERT INTO production.training_data
                (fecha_dato, ncodpers, product_code, feature_vector, label)
                VALUES (@fechaDato, @ncodpers, @productCode, CAST(@featureVector AS jsonb), @label)
                ON CONFLICT (fecha_dato, ncodpers, product_code) DO NOTHING";

            await using var cmd = new NpgsqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("fechaDato", record.FechaDato);
            cmd.Parameters.AddWithValue("ncodpers", record.Ncodpers);
            cmd.Parameters.AddWithValue("productCode", record.ProductCode);
            cmd.Parameters.AddWithValue("featureVector", System.Text.Json.JsonSerializer.Serialize(record.Features));
            cmd.Parameters.AddWithValue("label", record.Label);

            await cmd.ExecuteNonQueryAsync();
        }
    }

    public async Task<int> GetCustomerFeaturesCountAsync()
    {
        const string sql = "SELECT COUNT(*) FROM production.customer_features";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = new NpgsqlCommand(sql, connection);
        var result = await cmd.ExecuteScalarAsync();
        return result == null ? 0 : Convert.ToInt32(result);
    }

    public async Task<int> GetTrainingDataCountAsync()
    {
        const string sql = "SELECT COUNT(*) FROM production.training_data";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = new NpgsqlCommand(sql, connection);
        var result = await cmd.ExecuteScalarAsync();
        return result == null ? 0 : Convert.ToInt32(result);
    }
}