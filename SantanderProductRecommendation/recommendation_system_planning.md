# Planejamento: Sistema de Recomendação Enterprise (Santander Product Recommendation)

## 1. Visão Geral
Este projeto visa transcender tutoriais básicos de Machine Learning, implementando uma arquitetura de recomendação robusta, escalável e de nível corporativo utilizando o ecossistema **.NET** e **PostgreSQL (pgvector)**.

## 2. Pilares Arquiteturais

### A. Arquitetura de Dois Estágios
1.  **Retrieval (Recuperação):** Utilização do `pgvector` no PostgreSQL para realizar busca semântica aproximada (ANN). O objetivo é reduzir o espaço de busca de milhões de registros para os 50 candidatos mais relevantes em milissegundos.
2.  **Ranking (Ranqueamento):** Modelo de ML.NET (ex: LightGBM ou FastTree) que processa os candidatos retornados pelo estágio de Recuperação para prever a probabilidade exata de conversão/aquisição.

### B. Feature Store & Vetorização
*   **Vetorização de Perfil:** Transformação de dados tabulares (idade, renda, posse de produtos) em embeddings densos.
*   **Gestão de Estado Temporal:** Implementação de lógica de "Time-travel" para garantir que o treinamento reflita exatamente o estado do cliente no momento da transação, evitando *data leakage*.
*   **Persistência:** Uso do PostgreSQL como fonte da verdade para features estáticas e dinâmicas.

### C. Camada de Políticas (Gatekeeper)
*   Implementação de um motor de regras em .NET para pós-processamento.
*   Filtros de elegibilidade (Compliance, Risco de Crédito).
*   Deduplicação (não recomendar produtos que o cliente já possui).

### D. Feedback Loop
*   Captura de eventos de interação (cliques, visualizações, contratações).
*   Pipeline de re-treinamento ou ajuste de pesos baseado em feedback implícito e explícito.

## 3. Stack Tecnológica
*   **Linguagem:** C# / .NET 8+
*   **Banco de Dados:** PostgreSQL com extensão `pgvector` (solução unificada para relacional, vetorial, documentos via JSONB, cache e logs).
*   **ML Framework:** ML.NET para treinamento e inferência de ranking.
*   **Orquestração:** Abstrações de memória semântica (possível uso de Semantic Kernel).
*   **Processamento de Dados:**
    *   **CsvHelper:** Para streaming de dados de baixo consumo de memória.
    *   **Npgsql (Bulk Copy):** Para ingestão massiva de dados no PostgreSQL.
    *   **Microsoft.Data.Analysis (DataFrame):** Para manipulação exploratória pontual.

## 4. Desafios Técnicos a Resolver
1.  **Consistência Offline-Online:** Garantir que o cálculo de embeddings durante o treinamento seja idêntico ao cálculo em tempo real na API.
2.  **Latência:** Otimizar índices HNSW no Postgres para manter a resposta do estágio de Recuperação abaixo de 50ms.
3.  **Atualização de Vetores:** Definir a estratégia de atualização dos embeddings no banco conforme o comportamento do cliente muda.

## 5. Métricas de Sucesso
*   **Técnicas:** MAP@7 (Mean Average Precision), Latência P99, Recall no estágio de Retrieval.
*   **Negócio:** Taxa de Conversão, Diversidade de Recomendações, Novelty Score.

## 6. Infraestrutura e Padrões de Desenvolvimento
*   **Containerização:** Uso de Docker Compose para garantir um ambiente reprodutível com PostgreSQL e a extensão `pgvector`.
*   **Arquitetura de Dados:** Fluxo dividido entre **Tabela de Staging** (ingestão bruta via Bulk Copy com tipos básicos) e **Tabela de Produção/Features** (dados limpos, tipados e indexados).
*   **Schema:** Implementação de particionamento físico por `fecha_dato`, vital para a performance de buscas e joins em séries temporais de ~13 milhões de registros.
*   **Data Validation (DLQ):** Captura de erros de parsing no `CsvHelper` para logar ocorrências malformadas em repositório isolado, permitindo a continuidade do processo e análise/tratamento de segundo nível.
*   **Clean Code & Domain:** Tradução dos nomes técnicos do dataset (ex: `ind_cco_fin_ult1`) para classes de domínio e Enums legíveis em C#, utilizando o dicionário de dados como base.

## 6.1 Arquitetura do Endpoint de Upload (Data Ingestion)

### 6.1.1 API Endpoint

```
POST /api/v1/data-ingestion/upload
Content-Type: multipart/form-data

Request:
- file: IFormFile (train_ver2.csv ou test_ver2.csv)
- metadata: { source: "kaggle", type: "train|test", description: string }

Response (202 Accepted):
{
  "jobId": "guid",
  "status": "queued",
  "estimatedRecords": null,
  "uploadedAt": "datetime"
}
```

**Responsabilidades:**
- Validação básica (extensão .csv, tamanho máximo)
- Streaming direto para storage temporário (não carrega em memória)
- Criação de Job no sistema de background
- Retorna imediatamente (async pattern)

### 6.1.2 Storage Temporário

```
/temp-uploads/{jobId}/{original_filename}
```

**Características:**
- Armazenamento local ou Azure Blob Storage
- Cleanup automático após X dias (policy-based)
- Particionamento por Job ID para isolamento

### 6.1.3 Background Processing (Job Queue)

**Opções:**
- **Hangfire:** Dashboard UI, persistência em SQL Server/Postgres
- **Azure Functions:** Serverless, pay-per-use
- **.NET HostedService:** Simples, mas sem dashboard

**Job Pipeline:**
```
1. Validate File Schema
   ├─ Headers obrigatórios
   ├─ Encoding detection
   └─ Amostragem (primeiras 100 linhas)

2. Stream to Database (Staging)
   ├─ CsvHelper streaming (IEnumerable)
   ├─ Npgsql Binary Copy (bulk insert)
   └─ Batch size: 10.000 registros

3. Data Quality Checks
   ├─ Null counts por coluna
   ├─ Range validation (idade, renda)
   └─ DLQ (Dead Letter Queue) para registros inválidos

4. Migrate to Production
   ├─ Limpeza e tipagem
   ├─ Particionamento por fecha_dato
   └─ Criação de índices

5. Cleanup
   ├─ Remove arquivo temporário
   └─ Atualiza status do Job
```

### 6.1.4 Status Tracking & Monitoring

```
GET /api/v1/data-ingestion/jobs/{jobId}

Response:
{
  "jobId": "guid",
  "status": "processing|completed|failed",
  "progress": { "current": 500000, "total": 13000000, "percentage": 3.8 },
  "metrics": {
    "recordsProcessed": 500000,
    "recordsFailed": 23,
    "startTime": "datetime",
    "estimatedCompletion": "datetime"
  },
  "errors": [
    { "line": 1234, "field": "age", "error": "invalid value" }
  ]
}
```

### 6.1.5 Dead Letter Queue (DLQ)

**Tabela: `ingestion_dlq`**
```sql
- job_id
- line_number
- raw_data (text)
- error_message
- created_at
- processed_at (nullable)
```

**Propósito:**
- Não interrompe processamento por erros isolados
- Permite análise e correção posterior
- Re-processamento se necessário

### 6.1.6 Componentes da Arquitetura

#### A. IngestionController
```csharp
public class IngestionController : ControllerBase
{
    [HttpPost("upload")]
    public async Task<IActionResult> Upload(IFormFile file, IngestionMetadata metadata)
    {
        // 1. Validação
        // 2. Streaming para temp storage
        // 3. Criação de Job
        // 4. Retorna Job ID
    }
}
```

#### B. FileStorageService
```csharp
public interface IFileStorageService
{
    Task<string> SaveStreamAsync(Stream stream, string jobId, string filename);
    Task DeleteAsync(string path);
}
```

#### C. CsvValidationService
```csharp
public interface ICsvValidationService
{
    Task<ValidationResult> ValidateSchemaAsync(string filePath);
    Task<ValidationResult> ValidateSampleAsync(string filePath, int sampleSize = 100);
}
```

#### D. DataIngestionJob (Background)
```csharp
public class DataIngestionJob
{
    public async Task ExecuteAsync(string jobId, string filePath)
    {
        // Pipeline completo de processamento
        // Atualiza progresso periodicamente
        // Reporta erros para DLQ
    }
}
```

#### E. JobRepository
```csharp
public interface IJobRepository
{
    Task CreateAsync(IngestionJob job);
    Task UpdateProgressAsync(string jobId, int current, int total);
    Task CompleteAsync(string jobId, JobResult result);
    Task FailAsync(string jobId, string error);
}
```

### 6.1.7 Configurações

**appsettings.json:**
```json
{
  "Ingestion": {
    "MaxFileSizeMB": 500,
    "AllowedExtensions": [".csv"],
    "TempStoragePath": "/temp-uploads",
    "TempRetentionDays": 7,
    "BatchSize": 10000,
    "EnableDLQ": true
  }
}
```

### 6.1.8 Considerações de Performance

- **Streaming:** Nunca carregar arquivo inteiro em memória
- **Bulk Copy:** Usar Npgsql Binary Copy (100x mais rápido que INSERT)
- **Batch Processing:** Processar em batches de 10.000 registros
- **Parallel Processing:** Considerar paralelismo se PostgreSQL suportar
- **Connection Pooling:** Configurar pool adequado no Npgsql

### 6.1.9 Segurança

- **Autenticação:** JWT ou API Key
- **Autorização:** Role-based (Admin apenas)
- **Rate Limiting:** Prevenir abuso
- **File Validation:** Verificar magic numbers (não apenas extensão)
- **PII Logging:** Não logar dados sensíveis (renda, etc)

### 6.1.10 Observability

- **Structured Logging:** Serilog com sinks (Console, PostgreSQL, Seq)
- **Metrics:** Prometheus/Graphite para tracking de throughput
- **Tracing:** OpenTelemetry para rastrear pipeline completo
- **Health Checks:** `/health/ingestion` para monitoramento

### 6.1.11 Diagrama de Fluxo

```
Client Upload
    ↓
[API Controller] → Validação → Streaming
    ↓
[Temp Storage] ← Arquivo salvo
    ↓
[Job Queue] ← Job criado
    ↓
[Background Worker] ← Processa async
    ↓
├─ [Schema Validation]
├─ [CsvHelper Streaming]
├─ [PostgreSQL Binary Copy → Staging]
├─ [Data Quality Checks]
├─ [Migrate to Production]
└─ [Cleanup]
    ↓
[Job Repository] ← Status atualizado
    ↓
Client Polls Status ← GET /jobs/{id}
```

### 6.1.12 Alternativa: SignalR para Progresso Real-time

Opcionalmente, em vez de polling:
- Cliente conecta via SignalR
- Server push de progresso em tempo real
- Melhor UX para arquivos grandes

### 6.1.13 Multi-Source Strategy

```
IIngestionSource
├── FileUploadSource (endpoint HTTP)
├── LocalFileSource (CLI dev)
├── AzureBlobSource (produção futura)
└── S3Source (produção futura)
```

## 7. Roadmap de Desenvolvimento

| Fase | Atividade | Objetivo | Tempo Estimado |
| :--- | :--- | :--- | :--- |
| **1. Data Engineering & ETL** | Ingestão via CsvHelper e Npgsql | Converter `train_ver2.csv` em esquema relacional. Uso de Binary Copy para performance. | 1.5 - 2 Semanas |
| **2. Feature Engineering** | Lags e Targets via SQL | Criar lógica de "Novo Produto" e histórico temporal (lags) diretamente no PostgreSQL. | 2 Semanas |
| **3. Infraestrutura Vetorial** | Setup pgvector e Embeddings | Gerar vetores de perfil (ML.NET/ONNX) e configurar índices HNSW para busca rápida. | 2 Semanas |
| **4. Stage 1: Retrieval** | Implementação de Busca ANN | Desenvolver serviço .NET para busca semântica de candidatos no PostgreSQL. | 1 Semana |
| **5. Stage 2: Ranking** | Treinamento ML.NET | Treinar modelo de Ranking (LightGBM) para refinar a probabilidade dos candidatos. | 2 - 3 Semanas |
| **6. Orchestration** | API & Gatekeeper | Criar Web API .NET 8 com motor de regras de negócio e filtros de elegibilidade. | 2 Semanas |
| **7. Observability** | Feedback Loop | Implementar tracing de recomendações e captura de eventos de interação. | 1 Semana |

### Notas de Implementação do Roadmap:
- **Fases 1 e 2:** O foco é não sobrecarregar a memória. O processamento será feito por streaming (IEnumerable) e a lógica pesada de junção de dados delegada ao motor do Postgres.
- **Fase 3:** A vetorização deve ser idempotente, garantindo que o mesmo perfil resulte no mesmo vetor no treino e na inferência.
- **Fase 6:** O "Gatekeeper" atuará como um Middleware de decisão, separando a predição estatística da regra de negócio bancária.

## 7.1 Feature Engineering (Fase 2) - Implementação

### Visão Geral
A Feature Engineering é o processo de transformar dados brutos em variáveis (features) que um modelo de machine learning consegue usar para aprender padrões e fazer previsões. No contexto de recomendação de produtos bancários, isso envolve:

1. **IdentificarTargets**: Quais produtos o cliente "novamente contratou" naquele mês
2. **CriarFeaturesHistóricas**: Histórico de posse, trends, padrões temporais
3. **Time-Travel**: Garantir que cada registro reflita o estado do cliente Naquele momento (evitar data leakage)

### Pré-requisitos
- Dados ingeridos no schema `staging.customer_data_raw`
- PostgreSQL com extensão pgvector habilitada
- Dados do dataset Santander (train_ver2.csv processado)

---

### 1. Estrutura de Tabelas

#### 1.1 Tabela de Produtos Válidos (Lista de referência)
```sql
-- Tabela de referência dos 24 produtos possíveis
CREATE TABLE IF NOT EXISTS production.product_list (
    product_code VARCHAR(50) PRIMARY KEY,
    product_name VARCHAR(100),
    category VARCHAR(50),  -- conta, deposito, investimento, emprestimo, credito, servico
    is_active BOOLEAN DEFAULT TRUE,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

-- Inserir os 24 produtos do dataset Santander
INSERT INTO production.product_list (product_code, product_name, category) VALUES
    ('ind_ahor_fin_ult1', 'Poupança', 'conta'),
    ('ind_cco_fin_ult1', 'Corrente', 'conta'),
    ('ind_cno_fin_ult1', 'Folha de Pagamento', 'conta'),
    ('ind_ctju_fin_ult1', 'Júnior', 'conta'),
    ('ind_ctma_fin_ult1', 'Más Particular', 'conta'),
    ('ind_ctop_fin_ult1', 'Particular', 'conta'),
    ('ind_ctpp_fin_ult1', 'Particular Plus', 'conta'),
    ('ind_ecue_fin_ult1', 'e-Account', 'conta'),
    ('ind_viv_fin_ult1', 'Conta Casa', 'conta'),
    ('ind_deco_fin_ult1', 'Depósito Curto Prazo', 'deposito'),
    ('ind_deme_fin_ult1', 'Depósito Médio Prazo', 'deposito'),
    ('ind_dela_fin_ult1', 'Depósito Longo Prazo', 'deposito'),
    ('ind_fond_fin_ult1', 'Fundos', 'investimento'),
    ('ind_valo_fin_ult1', 'Valores Mobiliários', 'investimento'),
    ('ind_plan_fin_ult1', 'Pensão/Aposentadoria', 'investimento'),
    ('ind_hip_fin_ult1', 'Hipoteca', 'emprestimo'),
    ('ind_pres_fin_ult1', 'Empréstimos', 'emprestimo'),
    ('ind_tjcr_fin_ult1', 'Cartão de Crédito', 'credito'),
    ('ind_aval_fin_ult1', 'Garantias', 'credito'),
    ('ind_cder_fin_ult1', 'Derivados', 'servico'),
    ('ind_reca_fin_ult1', 'Impostos/Taxas', 'servico'),
    ('ind_nomina_ult1', 'Nómina', 'servico'),
    ('ind_nom_pens_ult1', 'Pensões', 'servico'),
    ('ind_recibo_ult1', 'Débito Direto', 'servico');
```

#### 1.2 Tabela de Features por Cliente-Mês
```sql
-- Tabela principal de features (uma linha por cliente por mês)
CREATE TABLE IF NOT EXISTS production.customer_features (
    fecha_dato DATE NOT NULL,
    ncodpers BIGINT NOT NULL,

    -- Features Demográficas
    age INTEGER,
    sexo VARCHAR(1),
    pais_residencia VARCHAR(2),
    segmento VARCHAR(150),
    ind_empleado VARCHAR(1),
    ind_actividad_cliente INTEGER,
    renta NUMERIC,
    antiguedad INTEGER,
    cod_prov INTEGER,
    nomprov VARCHAR(50),

    -- Produto Alvo (Target para treinamento)
    -- Indica qual produto o cliente contratou neste mês
    -- IMPORTANTE: Este é o produto que o modelo deve predizer
    target_product VARCHAR(50),

    -- Features Históricas (geradas via LAG)
    -- Quantos produtos tinha nos últimos meses
    products_count_lag1 INTEGER,
    products_count_lag2 INTEGER,
    products_count_lag3 INTEGER,

    -- Histórico de produtos (JSONB com lista de produtos que tinha)
    products_history_lag1 JSONB,
    products_history_lag2 JSONB,
    products_history_lag3 JSONB,

    -- Tendência: está contratando mais ou menos produtos?
    products_trend_lag1_3 INTEGER,

    -- Contagem de produtos por categoria
    cuenta_count INTEGER,
    deposito_count INTEGER,
    investimento_count INTEGER,
    emprestimo_count INTEGER,
    credito_count INTEGER,
    servico_count INTEGER,

    -- Features de Atividade
    has_recent_activity BOOLEAN,
    months_since_first_product INTEGER,
    months_since_last_contract INTEGER,

    -- Feature: Tempo desde que contratou cada categoria
    cuenta_months_inactive INTEGER,
    investimento_months_inactive INTEGER,
    emprestimo_months_inactive INTEGER,

    PRIMARY KEY (fecha_dato, ncodpers)
) PARTITION BY RANGE (fecha_dato);
```

#### 1.3 Tabela de Treinamento
```sql
-- Tabela专为 treinamento de modelo
-- Cada linha representa: cliente + mês + produto_candidato + features + label
CREATE TABLE IF NOT EXISTS production.training_data (
    id SERIAL PRIMARY KEY,
    fecha_dato DATE NOT NULL,
    ncodpers BIGINT NOT NULL,

    -- Produto candidato (um dos 24 produtos)
    product_code VARCHAR(50) NOT NULL,

    -- Features do cliente neste momento (antes de contratar)
    feature_vector JSONB NOT NULL,

    -- Label: 1 = contratou neste mês, 0 = não contratou
    label INTEGER NOT NULL,

    -- Metadados
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,

    UNIQUE(fecha_dato, ncodpers, product_code)
);

-- Índice para otimizar consultas de treinamento
CREATE INDEX idx_training_fecha_dato ON production.training_data(fecha_dato);
CREATE INDEX idx_training_label ON production.training_data(label);
CREATE INDEX idx_training_product ON production.training_data(product_code);

-- Tabela de validação (mesma estrutura, período diferente)
CREATE TABLE IF NOT EXISTS production.validation_data (
    id SERIAL PRIMARY KEY,
    fecha_dato DATE NOT NULL,
    ncodpers BIGINT NOT NULL,
    product_code VARCHAR(50) NOT NULL,
    feature_vector JSONB NOT NULL,
    label INTEGER NOT NULL,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    UNIQUE(fecha_dato, ncodpers, product_code)
);
```

---

### 2. Lógica de Processamento (SQL)

#### 2.1 Função: Calcular Target (Produto Novo)
```sql
-- Objetivo: Identificar QUAL produto o cliente contratou naquele mês
-- Lógica: Tinha 0 no mês anterior, tem 1 neste mês = NOVO produto

CREATE OR REPLACE FUNCTION production.calculate_target(
    p_ncodpers BIGINT,
    p_fecha_dato DATE,
    p_product_code VARCHAR(50)
) RETURNS INTEGER AS $$
DECLARE
    v_prev_month DATE;
    v_has_now INTEGER;
    v_had_before INTEGER;
BEGIN
    -- Mês Anterior
    v_prev_month = p_fecha_dato - INTERVAL '1 month';

    -- Verifica se tem o produto neste mês
    EXECUTE format(
        'SELECT %I FROM staging.customer_data_raw
         WHERE ncodpers = $1 AND fecha_dato = $2',
        p_product_code
    ) INTO v_has_now USING p_ncodpers, p_fecha_dato;

    -- Verifica se tinha no mês anterior
    EXECUTE format(
        'SELECT %I FROM staging.customer_data_raw
         WHERE ncodpers = $1 AND fecha_dato = $2',
        p_product_code
    ) INTO v_had_before USING p_ncodpers, v_prev_month;

    -- Se não tinha antes e tem agora = NOVO (label = 1)
    IF v_has_now = 1 AND (v_had_before IS NULL OR v_had_before = 0) THEN
        RETURN 1;
    END IF;

    RETURN 0;
END;
$$ LANGUAGE plpgsql;
```

#### 2.2 Função: Gerar Features Históricas (LAG)
```sql
-- Objetivo: Criar features de histórico usando Window Functions

CREATE OR REPLACE FUNCTION production.generate_lag_features()
RETURNS void AS $$
BEGIN
    -- Para cada cliente-mês, calcular features de meses anteriores

    -- 1. Contagem de produtos nos últimos 3 meses
    WITH product_counts AS (
        SELECT
            fecha_dato,
            ncodpers,
            -- Contagem de produtos (soma das colunas de produto)
            (COALESCE(ind_ahor_fin_ult1, 0) + COALESCE(ind_cco_fin_ult1, 0) +
             COALESCE(ind_cno_fin_ult1, 0) + COALESCE(ind_ctju_fin_ult1, 0) +
             COALESCE(ind_ctma_fin_ult1, 0) + COALESCE(ind_ctop_fin_ult1, 0) +
             COALESCE(ind_ctpp_fin_ult1, 0) + COALESCE(ind_ecue_fin_ult1, 0) +
             COALESCE(ind_viv_fin_ult1, 0) + COALESCE(ind_deco_fin_ult1, 0) +
             COALESCE(ind_deme_fin_ult1, 0) + COALESCE(ind_dela_fin_ult1, 0) +
             COALESCE(ind_fond_fin_ult1, 0) + COALESCE(ind_valo_fin_ult1, 0) +
             COALESCE(ind_plan_fin_ult1, 0) + COALESCE(ind_hip_fin_ult1, 0) +
             COALESCE(ind_pres_fin_ult1, 0) + COALESCE(ind_tjcr_fin_ult1, 0) +
             COALESCE(ind_aval_fin_ult1, 0) + COALESCE(ind_cder_fin_ult1, 0) +
             COALESCE(ind_reca_fin_ult1, 0) + COALESCE(ind_nomina_ult1, 0) +
             COALESCE(ind_nom_pens_ult1, 0) + COALESCE(ind_recibo_ult1, 0)) as total_products
        FROM staging.customer_data_raw
    )
    INSERT INTO production.customer_features (
        fecha_dato, ncodpers, products_count_lag1, products_count_lag2, products_count_lag3
    )
    SELECT
        curr.fecha_dato,
        curr.ncodpers,
        -- LAG: valor do mês anterior
        LAG(curr.total_products, 1) OVER (
            PARTITION BY curr.ncodpers
            ORDER BY curr.fecha_dato
        ) as products_count_lag1,
        LAG(curr.total_products, 2) OVER (
            PARTITION BY curr.ncodpers
            ORDER BY curr.fecha_dato
        ) as products_count_lag2,
        LAG(curr.total_products, 3) OVER (
            PARTITION BY curr.ncodpers
            ORDER BY curr.fecha_dato
        ) as products_count_lag3
    FROM product_counts curr
    ON CONFLICT (fecha_dato, ncodpers) DO UPDATE SET
        products_count_lag1 = EXCLUDED.products_count_lag1,
        products_count_lag2 = EXCLUDED.products_count_lag2,
        products_count_lag3 = EXCLUDED.products_count_lag3;

    -- 2. Tendência: média dos últimos 3 meses
    UPDATE production.customer_features cf
    SET products_trend_lag1_3 = (
        SELECT AVG(pc.total_products)
        FROM (
            SELECT total_products,
                   ROW_NUMBER() OVER (ORDER BY fecha_dato DESC) as rn
            FROM staging.customer_data_raw
            WHERE ncodpers = cf.ncodpers
              AND fecha_dato < cf.fecha_dato
            ORDER BY fecha_dato DESC
            LIMIT 3
        ) sub
    )
    WHERE cf.products_trend_lag1_3 IS NULL;
END;
$$ LANGUAGE plpgsql;
```

#### 2.3 Função: Gerar Dados de Treinamento
```sql
-- Objetivo: Gerar registros de treinamento para cada combinação cliente-mês-produto
-- Para cada cliente em cada mês, gerar uma linha para CADA um dos 24 produtos
-- com label indicando se contratou ou não naquele mês

CREATE OR REPLACE FUNCTION production.generate_training_data(
    p_start_date DATE,
    p_end_date DATE
) RETURNS void AS $$
DECLARE
    v_current_date DATE;
    v_product_code VARCHAR(50);
    v_products_array VARCHAR(50)[] := ARRAY[
        'ind_ahor_fin_ult1', 'ind_cco_fin_ult1', 'ind_cno_fin_ult1', 'ind_ctju_fin_ult1',
        'ind_ctma_fin_ult1', 'ind_ctop_fin_ult1', 'ind_ctpp_fin_ult1', 'ind_ecue_fin_ult1',
        'ind_viv_fin_ult1', 'ind_deco_fin_ult1', 'ind_deme_fin_ult1', 'ind_dela_fin_ult1',
        'ind_fond_fin_ult1', 'ind_valo_fin_ult1', 'ind_plan_fin_ult1', 'ind_hip_fin_ult1',
        'ind_pres_fin_ult1', 'ind_tjcr_fin_ult1', 'ind_aval_fin_ult1', 'ind_cder_fin_ult1',
        'ind_reca_fin_ult1', 'ind_nomina_ult1', 'ind_nom_pens_ult1', 'ind_recibo_ult1'
    ];
BEGIN
    v_current_date := p_start_date;

    WHILE v_current_date <= p_end_date LOOP
        -- Para cada produto
        FOREACH v_product_code IN ARRAY v_products_array LOOP
            -- Inserir dados de treinamento
            INSERT INTO production.training_data (
                fecha_dato, ncodpers, product_code, feature_vector, label
            )
            SELECT
                c.fecha_dato,
                c.ncodpers,
                v_product_code,
                jsonb_build_object(
                    'age', c.age,
                    'sexo', c.sexo,
                    'pais_residencia', c.pais_residencia,
                    'segmento', c.segmento,
                    'ind_empleado', c.ind_empleado,
                    'ind_actividad_cliente', c.ind_actividad_cliente,
                    'renta', c.renta,
                    'antiguedad', c.antiguedad,
                    'cod_prov', c.cod_prov,
                    'products_count_lag1', cf.products_count_lag1,
                    'products_count_lag2', cf.products_count_lag2,
                    'products_count_lag3', cf.products_count_lag3,
                    'products_trend_lag1_3', cf.products_trend_lag1_3
                ) as feature_vector,
                -- Label: 1 se contratou neste mês, 0 caso contrário
                COALESCE(case when c.ncodpers = cf.ncodpers then 1 else 0 end, 0) as label
            FROM staging.customer_data_raw c
            LEFT JOIN production.customer_features cf
                ON c.ncodpers = cf.ncodpers AND c.fecha_dato = cf.fecha_dato
            WHERE c.fecha_dato = v_current_date
            ON CONFLICT (fecha_dato, ncodpers, product_code) DO NOTHING;
        END LOOP;

        v_current_date := v_current_date + INTERVAL '1 month';
    END LOOP;
END;
$$ LANGUAGE plpgsql;
```

---

### 3. Scripts de Execução

#### 3.1 Script Principal de Feature Engineering
```sql
-- Script completo para executar Feature Engineering
-- Executar sequencialmente:

-- 1. Criar tabela de referência de produtos (apenas uma vez)
-- (código da seção 1.1)

-- 2. Popular tabela de produtos (apenas uma vez)
-- (código da seção 1.1 - INSERT)

-- 3. Criar tabelas de features e training
-- (código das seções 1.2 e 1.3)

-- 4. Gerar features históricas (pode ser executado múltiplas vezes)
-- SELECT production.generate_lag_features();

-- 5. Gerar dados de treinamento
-- SELECT production.generate_training_data('2015-01-28', '2015-05-28');

-- 6. Verificar estatísticas
-- SELECT label, COUNT(*) FROM production.training_data GROUP BY label;
```

#### 3.2 Script de Validação
```sql
-- Verificar qualidade dos dados de treinamento
-- Quantidade de positivos vs negativos
SELECT
    product_code,
    SUM(label) as positives,
    COUNT(*) as total,
    ROUND(SUM(label)::numeric / COUNT(*) * 100, 2) as positive_rate
FROM production.training_data
GROUP BY product_code
ORDER BY positive_rate DESC;
```

---

### 4. Componentes C#

#### 4.1Dto de Features
```csharp
namespace SantanderProductRecommendation.Domain.FeatureEngineering
{
    public class CustomerFeatures
    {
        public DateTime FechaDato { get; set; }
        public long Ncodpers { get; set; }

        // Features Demográficas
        public int? Age { get; set; }
        public string? Sexo { get; set; }
        public string? PaisResidencia { get; set; }
        public string? Segmento { get; set; }
        public string? IndEmpleado { get; set; }
        public int? IndActividadCliente { get; set; }
        public decimal? Renta { get; set; }
        public int? Antiguedad { get; set; }
        public int? CodProv { get; set; }

        // Target
        public string? TargetProduct { get; set; }

        // Features Históricas
        public int? ProductsCountLag1 { get; set; }
        public int? ProductsCountLag2 { get; set; }
        public int? ProductsCountLag3 { get; set; }
        public int? ProductsTrendLag1_3 { get; set; }

        // Contagens por categoria
        public int? CuentaCount { get; set; }
        public int? DepositoCount { get; set; }
        public int? InvestimentoCount { get; set; }
    }
}
```

#### 4.2Interface deFeatureEngineeringService
```csharp
namespace SantanderProductRecommendation.Services.FeatureEngineering.Interfaces
{
    public interface IFeatureEngineeringService
    {
        Task GenerateLagFeaturesAsync(DateTime startDate, DateTime endDate);
        Task GenerateTrainingDataAsync(DateTime startDate, DateTime endDate);
        Task<List<FeatureRecord>> GetTrainingDataAsync(DateTime startDate, DateTime endDate);
    }

    public class FeatureRecord
    {
        public DateTime FechaDato { get; set; }
        public long Ncodpers { get; set; }
        public string ProductCode { get; set; }
        public Dictionary<string, object> Features { get; set; }
        public int Label { get; set; }
    }
}
```

#### 4.3Implementa��ão deFeatureEngineeringService
```csharp
namespace SantanderProductRecommendation.Services.FeatureEngineering.Implementations
{
    public class FeatureEngineeringService : IFeatureEngineeringService
    {
        private readonly NpgsqlConnection _connection;
        private readonly ILogger<FeatureEngineeringService> _logger;

        public FeatureEngineeringService(
            NpgsqlConnection connection,
            ILogger<FeatureEngineeringService> logger)
        {
            _connection = connection;
            _logger = logger;
        }

        public async Task GenerateLagFeaturesAsync(DateTime startDate, DateTime endDate)
        {
            _logger.LogInformation("Generating lag features from {StartDate} to {EndDate}",
                startDate, endDate);

            using var cmd = new NpgsqlCommand("SELECT production.generate_lag_features()", _connection);
            await cmd.ExecuteNonQueryAsync();

            _logger.LogInformation("Lag features generated successfully");
        }

        public async Task GenerateTrainingDataAsync(DateTime startDate, DateTime endDate)
        {
            _logger.LogInformation("Generating training data from {StartDate} to {EndDate}",
                startDate, endDate);

            using var cmd = new NpgsqlCommand(
                "SELECT production.generate_training_data(@startDate, @endDate)",
                _connection);

            cmd.Parameters.AddWithValue("startDate", startDate);
            cmd.Parameters.AddWithValue("endDate", endDate);

            await cmd.ExecuteNonQueryAsync();

            _logger.LogInformation("Training data generated successfully");
        }

        public async Task<List<FeatureRecord>> GetTrainingDataAsync(DateTime startDate, DateTime endDate)
        {
            var records = new List<FeatureRecord>();

            using var cmd = new NpgsqlCommand(@"
                SELECT fecha_dato, ncodpers, product_code, feature_vector, label
                FROM production.training_data
                WHERE fecha_dato BETWEEN @startDate AND @endDate",
                _connection);

            cmd.Parameters.AddWithValue("startDate", startDate);
            cmd.Parameters.AddWithValue("endDate", endDate);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                records.Add(new FeatureRecord
                {
                   FechaDato = reader.GetDateTime(0),
                    Ncodpers = reader.GetInt64(1),
                    ProductCode = reader.GetString(2),
                    Features = JsonSerializer.Deserialize<Dictionary<string, object>>(
                        reader.GetString(3)),
                    Label = reader.GetInt32(4)
                });
            }

            return records;
        }
    }
}
```

---

### 5. Métricas de Qualidade

#### 5.1Verificações Obrigatórias
```sql
-- 1. Verificar distribuição de labels (deve ser desbalanceado - cerca de 1-3% positivos)
SELECT
    'Training' as dataset,
    COUNT(*) as total,
    SUM(label) as positives,
    ROUND(AVG(label) * 100, 2) as positive_rate
FROM production.training_data
UNION ALL
SELECT
    'Validation' as dataset,
    COUNT(*) as total,
    SUM(label) as positives,
    ROUND(AVG(label) * 100, 2) as positive_rate
FROM production.validation_data;

-- 2. Verificar produtos por período
SELECT
    fecha_dato,
    COUNT(DISTINCT ncodpers) as unique_customers,
    SUM(label) as total_new_products
FROM production.training_data
GROUP BY fecha_dato
ORDER BY fecha_dato;

-- 3. Verificar nulls em features críticas
SELECT
    'products_count_lag1' as feature,
    COUNT(*) - COUNT(products_count_lag1) as null_count
FROM production.customer_features
UNION ALL
SELECT
    'products_trend_lag1_3' as feature,
    COUNT(*) - COUNT(products_trend_lag1_3) as null_count
FROM production.customer_features;
```

---

### 6. Fluxo de Execução Recomendado

```
1. Executar scripts de criação de tabelas (1.1, 1.2, 1.3)
   ↓
2. Popular tabela de produtos (INSERT da seção 1.1)
   ↓
3. Gerar features históricas para todo o período
   SELECT production.generate_lag_features();
   ↓
4. Gerar dados de treinamento
   SELECT production.generate_training_data('2015-01-28', '2015-04-28');
   ↓
5. Verificar métricas de qualidade (seção 5)
   ↓
6. Se qualidade OK →Avançar para Fase 3 (Vetorização)
   ↓
7. Se qualidade ruim →Analisar e corrigir problemas
```

---

### 7. Observações Importantes

- **Time-Travel**: A cada registro deve conter APENAS informações disponíveis Naquele momento. Não usar dados de meses futuros.
- **Desbalanceamento**: O dataset terá ~1-3% de positivos. Usar técnicas como SMOTE ou class_weight no treinamento.
- **Performance**: Gerar training_data para milhões de registros pode levar horas. Considerar processamento em batches.
- **Idempotência**: Functions podem ser executadas múltiplas vezes sem efeito colateral (usar ON CONFLICT DO NOTHING/UPDATE).

## 8. Dicionário de Dados (Referência Técnica)

### Atributos do Cliente e Contexto
| Coluna | Descrição | Observação Técnica |
| :--- | :--- | :--- |
| **fecha_dato** | Data da partição | Chave de partição do banco e série temporal. |
| **ncodpers** | Código do cliente | Identificador único para agrupamento de histórico. |
| **ind_empleado** | Índice de empregado | A: ativo, B: ex-emp, F: filial, N: não emp, P: passivo. |
| **pais_residencia**| País de residência | Importante para regras de Compliance. |
| **sexo** | Sexo do cliente | Variável demográfica. |
| **age** | Idade | Requer limpeza (valores inconsistentes no dataset). |
| **fecha_alta** | Data de adesão | Data do primeiro contrato no banco. |
| **ind_nuevo** | Índice de novo cliente | 1 se registrado nos últimos 6 meses. |
| **antiguedad** | Antiguidade | Senioridade do cliente em meses. |
| **indrel** | Relação primária | 1 (Primário), 99 (Primário apenas no início do mês). |
| **ult_fec_cli_1t** | Última data primária | Data da última vez que foi cliente primário. |
| **indrel_1mes** | Tipo início do mês | 1 (Primário), 2 (Co-proprietário), P (Potencial), 3/4 (Anteriores). |
| **tiprel_1mes** | Relação início do mês | A (Ativo), I (Inativo), P (Ex-cliente), R (Potencial). |
| **indresi** | Índice de residência | S (Sim) ou N (Não) para residência no mesmo país do banco. |
| **indext** | Índice de estrangeiro | S (Sim) ou N (Não) se nasceu fora do país do banco. |
| **conyuemp** | Índice de cônjuge | 1 se for cônjuge de um empregado do banco. |
| **canal_entrada** | Canal de entrada | Canal utilizado para adesão do cliente. |
| **indfall** | Índice de falecimento | N/S. |
| **tipodom** | Tipo de endereço | 1 para endereço principal. |
| **cod_prov** | Código da província | Código geográfico da residência. |
| **nomprov** | Nome da província | Nome geográfico da residência. |
| **ind_actividad_cliente** | Índice de atividade | 1 (Ativo), 0 (Inativo). |
| **renta** | Renda familiar bruta | Variável numérica contínua (alvo de normalização). |
| **segmento** | Segmentação | 01 (VIP), 02 (Indivíduos), 03 (Universitários). |

### Produtos (Targets de Recomendação)
Os campos abaixo são booleanos (0/1) e representam a posse do produto no mês correspondente:

*   **Contas:** `ind_ahor_fin_ult1` (Poupança), `ind_cco_fin_ult1` (Corrente), `ind_cno_fin_ult1` (Folha de Pagamento), `ind_ctju_fin_ult1` (Júnior), `ind_ctma_fin_ult1` (Más Particular), `ind_ctop_fin_ult1` (Particular), `ind_ctpp_fin_ult1` (Particular Plus), `ind_ecue_fin_ult1` (e-Account), `ind_viv_fin_ult1` (Conta Casa).
*   **Depósitos e Investimentos:** `ind_deco_fin_ult1` (Curto Prazo), `ind_deme_fin_ult1` (Médio Prazo), `ind_dela_fin_ult1` (Longo Prazo), `ind_fond_fin_ult1` (Fundos), `ind_valo_fin_ult1` (Valores Mobiliários), `ind_plan_fin_ult1` (Pensões/Aposentadoria).
*   **Empréstimos e Crédito:** `ind_hip_fin_ult1` (Hipoteca), `ind_pres_fin_ult1` (Empréstimos), `ind_tjcr_fin_ult1` (Cartão de Crédito), `ind_aval_fin_ult1` (Garantias).
*   **Serviços Adicionais:** `ind_cder_fin_ult1` (Derivados), `ind_reca_fin_ult1` (Impostos/Taxas), `ind_nomina_ult1` (Nomina/Folha), `ind_nom_pens_ult1` (Pensões), `ind_recibo_ult1` (Débito Direto).

## 9. Cenários Enterprise Adicionais (Gaps Identificados)

### 9.1 A/B Testing e Experimentação
Em ambiente enterprise, modelos nunca são implantados sem validação contra baseline:
- **Framework de Experimentação:** Distribuição de tráfego entre modelos (champion vs challenger)
- **Statistical Significance Testing:** Determinação estatística de superioridade do novo modelo
- **Canary Deployment:** Liberação gradual (5% → 25% → 100%) com monitoramento contínuo
- **Metricas de Experimentação:** Comparação de CTR, conversão, e métricas técnicas entre versões

### 9.2 Model Serving e Versionamento
Estratégia para servir e gerenciar versões de modelos:
- **ONNX Export:** Exportar modelos ML.NET para ONNX para inferência otimizada em produção
- **Model Registry:** Repositório centralizado para versionamento (model_v1, model_v2 coexistindo)
- **Rollback Strategy:** Capacidade de reverter instantaneamente para versão anterior em caso de degradação
- **Rastreabilidade:** Log de qual versão de modelo gerou cada recomendação

### 9.3 Feature Drift e Model Drift
Monitoramento contínuo de degradação de performance:
- **Feature Drift Detection:** Monitoramento de distribuição de features ao longo do tempo
- **Model Drift Alerts:** Alertas automáticos quando performance decai além de threshold
- **Retraining Strategy:** Retreinamento agendado (mensal) ou trigger-based (quando drift detectado)
- **Baseline Comparison:** Comparação contínua com métricas de treinamento original

### 9.4 Explainability (XAI)
Transparência para reguladores e stakeholders:
- **SHAP Values:** Explicação de contribuição de cada feature para a recomendação
- **Audit Logs:** Registro de explicações para fins de compliance e auditoria
- **Interface de Explicação:** Dashboard para analistas entenderem decisões do modelo
- **Regulatory Compliance:** Atendimento a requisitos de explicabilidade em banking

### 9.5 Fairness e Bias Detection
Prevenção de discriminação inadvertida:
- **Fairness Testing:** Testes de disparate impact por idade, gênero, renda, região
- **Bias Metrics:** Métricas de igualdade de oportunidade e disparate impact
- **Bias Mitigation:** Técnicas de reponderação ou adversarial debiasing no treinamento
- **Fairness Audits:** Auditorias periódicas de viés no modelo

### 9.6 Cache Strategy
Otimização de latência e redução de carga:
- **Recomendação Cache:** Cache de recomendações (Redis?) com TTL apropriado (ex: 24h)
- **Feature Cache:** Cache de features estáticas que mudam raramente
- **Invalidation Strategy:** Política de invalidação quando perfil do cliente muda significativamente
- **Cache Warming:** Pré-carga de cache para clientes de alto valor

### 9.7 Batch vs Real-time Hybrid
Arquitetura híbrida para otimização de custo e latência:
- **Batch Processing:** Recomendações pré-calculadas noturnas para 80% dos clientes
- **Real-time Refinement:** Recálculo em tempo real para eventos de alta prioridade
- **Warm-start:** Cache populado por batch, refinado por eventos em real-time
- **Event Triggers:** Recomputação imediata após transações significativas

### 9.8 Exploration vs Exploitation (Multi-armed Bandits)
Balanceamento entre otimização e descoberta:
- **ε-greedy Strategy:** Pequena fração de exploração aleatória (ex: 5%)
- **Thompson Sampling:** Amostragem probabilística para balancear exploração/exploitation
- **Novelty Metrics:** Monitoramento de quão "novas" são as recomendações
- **Discovery Mechanism:** Garantia de que produtos novos recebem exposição inicial

### 9.9 Cold Start para Novos Produtos
Estratégia para produtos recém-lançados sem histórico:
- **Content-based Features:** Características intrínsecas do produto (taxa, risco, categoria)
- **Hybrid Approach:** Combinação de collaborative filtering com content-based filtering
- **Bootstrap Strategy:** Uso de dados de produtos similares como proxy inicial
- **Cold Start Period:** Período de coleta de dados antes de confiar no modelo

### 9.10 Contextualização Temporal e de Canal
Enriquecimento com contexto momentâneo:
- **Temporal Features:** Hora do dia, dia da semana, mês, sazonalidade
- **Channel Context:** Dispositivo (mobile vs web), canal de acesso (app, agência, call center)
- **Recent Events:** Transações recentes, saldos recentes, interações recentes
- **Session Context:** Comportamento na sessão atual (navegação, cliques)

### 9.11 Governança e Lineage de Dados
Rastreabilidade completa para compliance:
- **Data Lineage:** Rastreabilidade de qual versão de features treinou qual modelo
- **Data Catalog:** Catálogo centralizado de metadados de features e datasets
- **Access Logs:** Auditoria de acesso a dados sensíveis (renda, segmento)
- **Versioned Datasets:** Versionamento de datasets de treinamento e features

### 9.12 Backtesting e Simulação
Validação histórica antes de produção:
- **Historical Simulation:** Simulação de como o modelo teria se comportado nos últimos 6 meses
- **Backtest Metrics:** Comparação de métricas de backtest vs validação
- **Temporal Stability Analysis:** Análise de estabilidade do modelo ao longo do tempo
- **Stress Testing:** Testes em períodos de crise ou anomalias históricas

### 9.13 Ensemble de Modelos
Robustez através de diversidade:
- **Multiple Algorithms:** Combinação de LightGBM, FastTree, e outros algoritmos
- **Stacking/Blending:** Meta-modelo para combinar predições de modelos base
- **Diversity Strategy:** Garantir que modelos base tenham erros não correlacionados
- **Ensemble Weighting:** Pesos dinâmicos baseados em performance recente

### 9.14 Orquestração de ML Pipelines
Automação do ciclo de vida:
- **Pipeline Orchestration:** Airflow, Azure ML, ou GitHub Actions para automação
- **CI/CD for ML:** Pipeline de ETL → Feature Engineering → Training → Validation → Deploy
- **Step Monitoring:** Monitoramento de cada etapa com alertas de falha
- **Automated Retraining:** Gatilhos automáticos para retreinamento

### 9.15 Segurança e Privacidade
Proteção de dados sensíveis:
- **PII Protection:** Proteção de informações pessoais identificáveis
- **Encryption:** Encryption at rest e in transit para features e modelos
- **RBAC:** Role-based access control para acesso a features e modelos
- **Compliance:** GDPR/LGPD compliance para logs de recomendações e dados de treinamento

## 10. Priorização de Implementação

### Fase 1 (Core - Já Planejado)
- Fases 1-7 do roadmap original (ETL, Features, Retrieval, Ranking, Orchestration, Observability)

### Fase 2 (Enterprise Essentials)
- **Model Versionamento:** Export ONNX e model registry
- **A/B Testing Framework:** Capacidade de experimentação
- **Cache Strategy:** Redis para otimização de latência
- **Feature Drift Monitoring:** Alertas automáticos de degradação

### Fase 3 (Advanced Enterprise)
- **Explainability (XAI):** SHAP values e audit logs
- **Fairness Detection:** Testes de viés e mitigação
- **Batch vs Real-time Hybrid:** Arquitetura híbrida
- **Exploration vs Exploitation:** Multi-armed bandits

### Fase 4 (Maturity & Compliance)
- **Governança & Lineage:** Rastreabilidade completa
- **Backtesting:** Simulação histórica
- **Ensemble Models:** Combinação de modelos
- **Orquestração Completa:** CI/CD para ML

### Questionamentos
Antes de implementarmos, ajuda entender:                                                                                                                                               SantanderProductRecommendation:

     1. Qual seu foco principal agora? É entender a arquitetura conceitual ou já vai para código?                                                                                                                                   
                                                                                                                                                                                              ⬖ Getting started                ✕    
     2. Você tem restrições de dados? O dataset Santander já está disponível localmente ou precisa baixar?                                                                                                                          
                                                                                                                                                                                                OpenCode includes free models       
     3. Qual profundidade? Você quer cobrir o design completo ou focar em uma fase específica (ex: só feature engineering ou só retrieval)?                                                     so you can start immediately.       
                                                                                                                                                                                                                                    
     4. Ambientação? Você quer usar DockerCompose local ou prefere cloud-native (Azure/AWS)?                                                                                                    Connect from 75+ providers to       
                                                                                                                                                                                                use other models, including         
     Esses inputs vão ajudar a refinar o planning antes de qualquer implementação.  

---
*Documento gerado para guiar a implementação de um sistema de recomendação dinâmico e profissional.*