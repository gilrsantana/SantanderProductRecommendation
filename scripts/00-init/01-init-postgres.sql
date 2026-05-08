-- Inicialização do PostgreSQL para Santander Product Recommendation
-- Solução unificada: Relacional + Vetorial + Documentos (JSONB) + Cache/Logs

-- Habilitar extensão pgvector para dados vetoriais
CREATE EXTENSION IF NOT EXISTS vector;

-- Habilitar extensão para funções adicionais
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";
CREATE EXTENSION IF NOT EXISTS "pg_trgm";

-- Criar schemas
CREATE SCHEMA IF NOT EXISTS staging;
CREATE SCHEMA IF NOT EXISTS production;
CREATE SCHEMA IF NOT EXISTS audit;
CREATE SCHEMA IF NOT EXISTS feature_store;
CREATE SCHEMA IF NOT EXISTS cache;
CREATE SCHEMA IF NOT EXISTS documents;

-- ============================================================================
-- STAGING: Dados brutos de ingestão
-- ============================================================================

CREATE TABLE IF NOT EXISTS staging.customer_data_raw (
    id SERIAL PRIMARY KEY,
    fecha_dato DATE NOT NULL,
    ncodpers BIGINT NOT NULL,
    ind_empleado VARCHAR(1),
    pais_residencia VARCHAR(2),
    sexo VARCHAR(1),
    age INTEGER,
    fecha_alta DATE,
    ind_nuevo INTEGER,
    antiguedad INTEGER,
    indrel INTEGER,
    ult_fec_cli_1t DATE,
    indrel_1mes VARCHAR(1),
    tiprel_1mes VARCHAR(1),
    indresi VARCHAR(1),
    indext VARCHAR(1),
    conyuemp INTEGER,
    canal_entrada VARCHAR(20),
    indfall VARCHAR(1),
    tipodom INTEGER,
    cod_prov INTEGER,
    nomprov VARCHAR(50),
    ind_actividad_cliente INTEGER,
    renta NUMERIC,
    segmento VARCHAR(150),
    -- Produtos (24 colunas booleanas)
    ind_ahor_fin_ult1 INTEGER,
    ind_aval_fin_ult1 INTEGER,
    ind_cco_fin_ult1 INTEGER,
    ind_cder_fin_ult1 INTEGER,
    ind_cno_fin_ult1 INTEGER,
    ind_ctju_fin_ult1 INTEGER,
    ind_ctma_fin_ult1 INTEGER,
    ind_ctop_fin_ult1 INTEGER,
    ind_ctpp_fin_ult1 INTEGER,
    ind_deco_fin_ult1 INTEGER,
    ind_deme_fin_ult1 INTEGER,
    ind_dela_fin_ult1 INTEGER,
    ind_ecue_fin_ult1 INTEGER,
    ind_fond_fin_ult1 INTEGER,
    ind_hip_fin_ult1 INTEGER,
    ind_plan_fin_ult1 INTEGER,
    ind_pres_fin_ult1 INTEGER,
    ind_reca_fin_ult1 INTEGER,
    ind_tjcr_fin_ult1 INTEGER,
    ind_valo_fin_ult1 INTEGER,
    ind_viv_fin_ult1 INTEGER,
    ind_nomina_ult1 INTEGER,
    ind_nom_pens_ult1 INTEGER,
    ind_recibo_ult1 INTEGER,
    -- Metadados de ingestão
    ingestion_job_id UUID,
    ingested_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    raw_line_number INTEGER
);

CREATE INDEX idx_staging_fecha_dato ON staging.customer_data_raw(fecha_dato);
CREATE INDEX idx_staging_ncodpers ON staging.customer_data_raw(ncodpers);
CREATE INDEX idx_staging_job_id ON staging.customer_data_raw(ingestion_job_id);

-- ============================================================================
-- PRODUCTION: Dados limpos e particionados
-- ============================================================================

CREATE TABLE IF NOT EXISTS production.customers (
    fecha_dato DATE NOT NULL,
    ncodpers BIGINT NOT NULL,
    ind_empleado VARCHAR(1),
    pais_residencia VARCHAR(2),
    sexo VARCHAR(1),
    age INTEGER,
    fecha_alta DATE,
    ind_nuevo INTEGER,
    antiguedad INTEGER,
    indrel INTEGER,
    ult_fec_cli_1t DATE,
    indrel_1mes VARCHAR(1),
    tiprel_1mes VARCHAR(1),
    indresi VARCHAR(1),
    indext VARCHAR(1),
    conyuemp INTEGER,
    canal_entrada VARCHAR(20),
    indfall VARCHAR(1),
    tipodom INTEGER,
    cod_prov INTEGER,
    nomprov VARCHAR(50),
    ind_actividad_cliente INTEGER,
    renta NUMERIC,
    segmento VARCHAR(150),
    -- Produtos (24 colunas booleanas)
    ind_ahor_fin_ult1 INTEGER,
    ind_aval_fin_ult1 INTEGER,
    ind_cco_fin_ult1 INTEGER,
    ind_cder_fin_ult1 INTEGER,
    ind_cno_fin_ult1 INTEGER,
    ind_ctju_fin_ult1 INTEGER,
    ind_ctma_fin_ult1 INTEGER,
    ind_ctop_fin_ult1 INTEGER,
    ind_ctpp_fin_ult1 INTEGER,
    ind_deco_fin_ult1 INTEGER,
    ind_deme_fin_ult1 INTEGER,
    ind_dela_fin_ult1 INTEGER,
    ind_ecue_fin_ult1 INTEGER,
    ind_fond_fin_ult1 INTEGER,
    ind_hip_fin_ult1 INTEGER,
    ind_plan_fin_ult1 INTEGER,
    ind_pres_fin_ult1 INTEGER,
    ind_reca_fin_ult1 INTEGER,
    ind_tjcr_fin_ult1 INTEGER,
    ind_valo_fin_ult1 INTEGER,
    ind_viv_fin_ult1 INTEGER,
    ind_nomina_ult1 INTEGER,
    ind_nom_pens_ult1 INTEGER,
    ind_recibo_ult1 INTEGER,
    PRIMARY KEY (fecha_dato, ncodpers)
) PARTITION BY RANGE (fecha_dato);

-- Criar partições (ajustar datas conforme necessário)
CREATE TABLE IF NOT EXISTS production.customers_2015_01 PARTITION OF production.customers
    FOR VALUES FROM ('2015-01-01') TO ('2015-02-01');

CREATE TABLE IF NOT EXISTS production.customers_2015_02 PARTITION OF production.customers
    FOR VALUES FROM ('2015-02-01') TO ('2015-03-01');

CREATE TABLE IF NOT EXISTS production.customers_2015_03 PARTITION OF production.customers
    FOR VALUES FROM ('2015-03-01') TO ('2015-04-01');

CREATE TABLE IF NOT EXISTS production.customers_2015_04 PARTITION OF production.customers
    FOR VALUES FROM ('2015-04-01') TO ('2015-05-01');

CREATE TABLE IF NOT EXISTS production.customers_2015_05 PARTITION OF production.customers
    FOR VALUES FROM ('2015-05-01') TO ('2015-06-01');

CREATE TABLE IF NOT EXISTS production.customers_2015_06 PARTITION OF production.customers
    FOR VALUES FROM ('2015-06-01') TO ('2015-07-01');

-- ============================================================================
-- FEATURE STORE: Embeddings vetoriais
-- ============================================================================

CREATE TABLE IF NOT EXISTS feature_store.customer_embeddings (
    ncodpers BIGINT PRIMARY KEY,
    embedding vector(256),
    embedding_version VARCHAR(20) DEFAULT 'v1',
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

-- Índice HNSW para busca aproximada de vizinhos
CREATE INDEX idx_embeddings_hnsw ON feature_store.customer_embeddings 
    USING hnsw (embedding vector_cosine_ops)
    WITH (m = 16, ef_construction = 64);

-- Trigger para atualizar timestamp
CREATE OR REPLACE FUNCTION update_updated_at_column()
RETURNS TRIGGER AS $$
BEGIN
    NEW.updated_at = CURRENT_TIMESTAMP;
    RETURN NEW;
END;
$$ language 'plpgsql';

CREATE TRIGGER update_customer_embeddings_updated_at BEFORE UPDATE
    ON feature_store.customer_embeddings
    FOR EACH ROW EXECUTE FUNCTION update_updated_at_column();

-- ============================================================================
-- DOCUMENTS (JSONB): Catálogo de produtos, perfis, experimentação
-- ============================================================================

-- Catálogo de produtos
CREATE TABLE IF NOT EXISTS documents.product_catalog (
    product_id VARCHAR(50) PRIMARY KEY,
    data JSONB NOT NULL,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

-- Validação via check constraint (exemplo)
ALTER TABLE documents.product_catalog 
    ADD CONSTRAINT check_product_name 
    CHECK (data ? 'name' AND data->>'name' IS NOT NULL);

ALTER TABLE documents.product_catalog 
    ADD CONSTRAINT check_product_category 
    CHECK (data ? 'category' AND data->>'category' IN ('conta', 'deposito', 'investimento', 'emprestimo', 'credito', 'servico'));

-- Índices GIN para busca em JSONB
CREATE INDEX idx_product_catalog_data ON documents.product_catalog USING GIN (data);
CREATE INDEX idx_product_catalog_category ON documents.product_catalog USING GIN ((data->'category') jsonb_path_ops);
CREATE INDEX idx_product_catalog_active ON documents.product_catalog USING GIN ((data->'active') jsonb_path_ops);

-- Perfis de clientes enriquecidos
CREATE TABLE IF NOT EXISTS documents.customer_profiles (
    customer_id VARCHAR(50) PRIMARY KEY,
    data JSONB NOT NULL,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX idx_customer_profiles_data ON documents.customer_profiles USING GIN (data);
CREATE INDEX idx_customer_profiles_tags ON documents.customer_profiles USING GIN ((data->'tags'));

-- Experimentação (A/B Testing)
CREATE TABLE IF NOT EXISTS documents.experiments (
    experiment_id VARCHAR(50) PRIMARY KEY,
    data JSONB NOT NULL,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX idx_experiments_data ON documents.experiments USING GIN (data);
CREATE INDEX idx_experiments_status ON documents.experiments USING GIN ((data->'status'));

-- Atribuições de experimentos
CREATE TABLE IF NOT EXISTS documents.experiment_assignments (
    id SERIAL PRIMARY KEY,
    experiment_id VARCHAR(50) NOT NULL,
    customer_id VARCHAR(50) NOT NULL,
    data JSONB NOT NULL,
    assigned_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    UNIQUE(experiment_id, customer_id)
);

CREATE INDEX idx_experiment_assignments_exp_customer ON documents.experiment_assignments(experiment_id, customer_id);
CREATE INDEX idx_experiment_assignments_customer ON documents.experiment_assignments(customer_id);

-- Configurações do sistema
CREATE TABLE IF NOT EXISTS documents.system_config (
    key VARCHAR(100) PRIMARY KEY,
    value JSONB NOT NULL,
    description TEXT,
    updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX idx_system_config_data ON documents.system_config USING GIN (value);

-- Inserir configurações iniciais
INSERT INTO documents.system_config (key, value, description) VALUES
    ('recommendation.max_candidates', '{"value": 50}', 'Número máximo de candidatos no estágio de retrieval'),
    ('recommendation.min_score_threshold', '{"value": 0.1}', 'Score mínimo para considerar uma recomendação'),
    ('cache.ttl_seconds', '{"value": 86400}', 'TTL do cache de recomendações em segundos (24h)')
ON CONFLICT (key) DO NOTHING;

-- ============================================================================
-- CACHE: Tabelas otimizadas para cache de recomendações
-- ============================================================================

-- Cache de recomendações por cliente
CREATE TABLE IF NOT EXISTS cache.recommendation_cache (
    cache_key VARCHAR(255) PRIMARY KEY,
    customer_id BIGINT NOT NULL,
    recommendations JSONB NOT NULL,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    expires_at TIMESTAMP NOT NULL,
    model_version VARCHAR(20)
);

CREATE INDEX idx_cache_customer_id ON cache.recommendation_cache(customer_id);
CREATE INDEX idx_cache_expires_at ON cache.recommendation_cache(expires_at);

-- Função para limpar cache expirado
CREATE OR REPLACE FUNCTION cleanup_expired_cache()
RETURNS void AS $$
BEGIN
    DELETE FROM cache.recommendation_cache WHERE expires_at < CURRENT_TIMESTAMP;
END;
$$ LANGUAGE plpgsql;

-- Cache de features estáticas
CREATE TABLE IF NOT EXISTS cache.feature_cache (
    cache_key VARCHAR(255) PRIMARY KEY,
    feature_data JSONB NOT NULL,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    expires_at TIMESTAMP NOT NULL
);

CREATE INDEX idx_feature_cache_expires_at ON cache.feature_cache(expires_at);

-- ============================================================================
-- AUDIT: Logs e rastreamento
-- ============================================================================

-- Dead Letter Queue (DLQ) de ingestão
CREATE TABLE IF NOT EXISTS audit.ingestion_dlq (
    id SERIAL PRIMARY KEY,
    job_id UUID NOT NULL,
    line_number INTEGER NOT NULL,
    raw_data TEXT NOT NULL,
    error_message TEXT NOT NULL,
    error_category VARCHAR(50),
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    processed_at TIMESTAMP,
    retry_count INTEGER DEFAULT 0
);

CREATE INDEX idx_dlq_job_id ON audit.ingestion_dlq(job_id);
CREATE INDEX idx_dlq_error_category ON audit.ingestion_dlq(error_category);

-- Jobs de ingestão
CREATE TABLE IF NOT EXISTS audit.ingestion_jobs (
    job_id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    source VARCHAR(50) NOT NULL,
    file_name VARCHAR(255) NOT NULL,
    file_size_bytes BIGINT,
    status VARCHAR(20) NOT NULL,
    total_records INTEGER,
    processed_records INTEGER DEFAULT 0,
    failed_records INTEGER DEFAULT 0,
    started_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    completed_at TIMESTAMP,
    error_message TEXT,
    metadata JSONB
);

CREATE INDEX idx_jobs_status ON audit.ingestion_jobs(status);
CREATE INDEX idx_jobs_started_at ON audit.ingestion_jobs(started_at);

-- Logs de aplicação (estruturados em JSONB)
CREATE TABLE IF NOT EXISTS audit.application_logs (
    id SERIAL PRIMARY KEY,
    timestamp TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    level VARCHAR(20) NOT NULL,
    message TEXT NOT NULL,
    source VARCHAR(100),
    context JSONB,
    user_id VARCHAR(50),
    request_id VARCHAR(50),
    duration_ms INTEGER
);

CREATE INDEX idx_app_logs_timestamp ON audit.application_logs(timestamp DESC);
CREATE INDEX idx_app_logs_level ON audit.application_logs(level);
CREATE INDEX idx_app_logs_source ON audit.application_logs(source);
CREATE INDEX idx_app_logs_request_id ON audit.application_logs(request_id);
CREATE INDEX idx_app_logs_user_id ON audit.application_logs(user_id);
CREATE INDEX idx_app_logs_context ON audit.application_logs USING GIN (context);

-- Logs de recomendações
CREATE TABLE IF NOT EXISTS audit.recommendation_logs (
    id SERIAL PRIMARY KEY,
    ncodpers BIGINT NOT NULL,
    model_version VARCHAR(20),
    recommendation_date TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    recommended_products JSONB NOT NULL,
    scores JSONB,
    context JSONB,
    user_action VARCHAR(50),
    action_timestamp TIMESTAMP
);

CREATE INDEX idx_recommendation_ncodpers ON audit.recommendation_logs(ncodpers);
CREATE INDEX idx_recommendation_date ON audit.recommendation_logs(recommendation_date);
CREATE INDEX idx_recommendation_model_version ON audit.recommendation_logs(model_version);
CREATE INDEX idx_recommendation_context ON audit.recommendation_logs USING GIN (context);

-- Eventos de recomendação (detalhados)
CREATE TABLE IF NOT EXISTS audit.recommendation_events (
    id SERIAL PRIMARY KEY,
    customer_id VARCHAR(50) NOT NULL,
    timestamp TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    event_type VARCHAR(50) NOT NULL,
    products JSONB NOT NULL,
    model_version VARCHAR(20),
    channel VARCHAR(50),
    device VARCHAR(50),
    session_id VARCHAR(50),
    context JSONB
);

CREATE INDEX idx_rec_events_customer_timestamp ON audit.recommendation_events(customer_id, timestamp DESC);
CREATE INDEX idx_rec_events_event_type ON audit.recommendation_events(event_type);
CREATE INDEX idx_rec_events_session_id ON audit.recommendation_events(session_id);
CREATE INDEX idx_rec_events_context ON audit.recommendation_events USING GIN (context);

-- ============================================================================
-- PERMISSÕES
-- ============================================================================

GRANT ALL PRIVILEGES ON ALL TABLES IN SCHEMA public TO santander_user;
GRANT ALL PRIVILEGES ON ALL TABLES IN SCHEMA staging TO santander_user;
GRANT ALL PRIVILEGES ON ALL TABLES IN SCHEMA production TO santander_user;
GRANT ALL PRIVILEGES ON ALL TABLES IN SCHEMA audit TO santander_user;
GRANT ALL PRIVILEGES ON ALL TABLES IN SCHEMA feature_store TO santander_user;
GRANT ALL PRIVILEGES ON ALL TABLES IN SCHEMA cache TO santander_user;
GRANT ALL PRIVILEGES ON ALL TABLES IN SCHEMA documents TO santander_user;

GRANT ALL PRIVILEGES ON ALL SEQUENCES IN SCHEMA public TO santander_user;
GRANT ALL PRIVILEGES ON ALL SEQUENCES IN SCHEMA staging TO santander_user;
GRANT ALL PRIVILEGES ON ALL SEQUENCES IN SCHEMA production TO santander_user;
GRANT ALL PRIVILEGES ON ALL SEQUENCES IN SCHEMA audit TO santander_user;
GRANT ALL PRIVILEGES ON ALL SEQUENCES IN SCHEMA feature_store TO santander_user;
GRANT ALL PRIVILEGES ON ALL SEQUENCES IN SCHEMA cache TO santander_user;
GRANT ALL PRIVILEGES ON ALL SEQUENCES IN SCHEMA documents TO santander_user;

GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA public TO santander_user;
GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA audit TO santander_user;

-- ============================================================================
-- FUNÇÕES ÚTEIS
-- ============================================================================

-- Função para limpar logs antigos (manter últimos 90 dias)
CREATE OR REPLACE FUNCTION cleanup_old_logs()
RETURNS void AS $$
BEGIN
    DELETE FROM audit.application_logs WHERE timestamp < CURRENT_TIMESTAMP - INTERVAL '90 days';
    DELETE FROM audit.recommendation_events WHERE timestamp < CURRENT_TIMESTAMP - INTERVAL '90 days';
END;
$$ LANGUAGE plpgsql;

-- Função para obter estatísticas do cache
CREATE OR REPLACE FUNCTION get_cache_stats()
RETURNS TABLE (
    total_entries BIGINT,
    expired_entries BIGINT,
    active_entries BIGINT,
    avg_age_hours NUMERIC
) AS $$
BEGIN
    RETURN QUERY
    SELECT 
        COUNT(*) as total_entries,
        COUNT(*) FILTER (WHERE expires_at < CURRENT_TIMESTAMP) as expired_entries,
        COUNT(*) FILTER (WHERE expires_at >= CURRENT_TIMESTAMP) as active_entries,
        AVG(EXTRACT(EPOCH FROM (CURRENT_TIMESTAMP - created_at)) / 3600) as avg_age_hours
    FROM cache.recommendation_cache;
END;
$$ LANGUAGE plpgsql;
