-- Feature Engineering - Init Script
-- Cria a estrutura de tabelas necessária para Feature Engineering
-- Pode ser executado ANTES da ingestão de dados
-- Execution: psql -U admin -d santander_recommendation -f scripts/init-feature-engineering.sql

-- ============================================================================
-- ESTRUTURA DE TABELAS (Phase 2)
-- ============================================================================

-- 1. Tabela de Reference dos 24 Produtos
CREATE TABLE IF NOT EXISTS production.product_list (
    product_code VARCHAR(50) PRIMARY KEY,
    product_name VARCHAR(100),
    category VARCHAR(50),
    is_active BOOLEAN DEFAULT TRUE,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

-- 2. Tabela de Features por Cliente-Mês
CREATE TABLE IF NOT EXISTS production.customer_features (
    fecha_dato DATE NOT NULL,
    ncodpers BIGINT NOT NULL,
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
    target_product VARCHAR(50),
    products_count_lag1 INTEGER,
    products_count_lag2 INTEGER,
    products_count_lag3 INTEGER,
    products_trend_lag1_3 NUMERIC,
    cuenta_count INTEGER,
    deposito_count INTEGER,
    investimento_count INTEGER,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (fecha_dato, ncodpers)
);

CREATE INDEX IF NOT EXISTS idx_cf_ncodpers ON production.customer_features(ncodpers);
CREATE INDEX IF NOT EXISTS idx_cf_fecha_dato ON production.customer_features(fecha_dato);

-- 3. Tabela de Treinamento
CREATE TABLE IF NOT EXISTS production.training_data (
    id SERIAL PRIMARY KEY,
    fecha_dato DATE NOT NULL,
    ncodpers BIGINT NOT NULL,
    product_code VARCHAR(50) NOT NULL,
    feature_vector JSONB NOT NULL,
    label INTEGER NOT NULL DEFAULT 0,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    UNIQUE(fecha_dato, ncodpers, product_code)
);

CREATE INDEX IF NOT EXISTS idx_td_fecha_dato ON production.training_data(fecha_dato);
CREATE INDEX IF NOT EXISTS idx_td_label ON production.training_data(label);
CREATE INDEX IF NOT EXISTS idx_td_product ON production.training_data(product_code);
CREATE INDEX IF NOT EXISTS idx_td_ncodpers ON production.training_data(ncodpers);

-- 4. Tabela de Validacao
CREATE TABLE IF NOT EXISTS production.validation_data (
    id SERIAL PRIMARY KEY,
    fecha_dato DATE NOT NULL,
    ncodpers BIGINT NOT NULL,
    product_code VARCHAR(50) NOT NULL,
    feature_vector JSONB NOT NULL,
    label INTEGER NOT NULL DEFAULT 0,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    UNIQUE(fecha_dato, ncodpers, product_code)
);

CREATE INDEX IF NOT EXISTS idx_vd_fecha_dato ON production.validation_data(fecha_dato);
CREATE INDEX IF NOT EXISTS idx_vd_label ON production.validation_data(label);
CREATE INDEX IF NOT EXISTS idx_vd_product ON production.validation_data(product_code);
CREATE INDEX IF NOT EXISTS idx_vd_ncodpers ON production.validation_data(ncodpers);

-- 5. Tabela de Jobs (para tracking de processamento)
CREATE TABLE IF NOT EXISTS audit.feature_jobs (
    id UUID PRIMARY KEY,
    type VARCHAR(50) NOT NULL,
    status VARCHAR(20) NOT NULL DEFAULT 'queued',
    start_date DATE NOT NULL,
    end_date DATE NOT NULL,
    batch_size INTEGER DEFAULT 10000,
    started_at TIMESTAMP,
    completed_at TIMESTAMP,
    error_message TEXT,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_fj_status ON audit.feature_jobs(status);
CREATE INDEX IF NOT EXISTS idx_fj_type ON audit.feature_jobs(type);