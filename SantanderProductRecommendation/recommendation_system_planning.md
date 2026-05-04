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