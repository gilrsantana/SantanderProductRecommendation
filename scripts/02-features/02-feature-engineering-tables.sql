-- Feature Engineering - Fase 2
-- Criação de tabelas e funções para processamento

-- ============================================================================
-- 1. TABELAS
-- ============================================================================

-- 1.1 Tabela de Produtos Válidos
CREATE TABLE IF NOT EXISTS production.product_list (
    product_code VARCHAR(50) PRIMARY KEY,
    product_name VARCHAR(100),
    category VARCHAR(50),
    is_active BOOLEAN DEFAULT TRUE,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

INSERT INTO production.product_list (product_code, product_name, category) VALUES
    -- Account (9 produtos)
    ('ind_ahor_fin_ult1', 'Saving Account', 'account'),
    ('ind_cco_fin_ult1', 'Current Account', 'account'),
    ('ind_cno_fin_ult1', 'Payroll Account', 'account'),
    ('ind_ctju_fin_ult1', 'Junior Account', 'account'),
    ('ind_ctma_fin_ult1', 'Mas Particular Account', 'account'),
    ('ind_ctop_fin_ult1', 'Particular Account', 'account'),
    ('ind_ctpp_fin_ult1', 'Particular Plus Account', 'account'),
    ('ind_ecue_fin_ult1', 'E-Account', 'account'),
    ('ind_viv_fin_ult1', 'Home Account', 'account'),
    -- Deposit (3 produtos)
    ('ind_deco_fin_ult1', 'Deposits Short Term', 'deposit'),
    ('ind_deme_fin_ult1', 'Deposits Medium Term', 'deposit'),
    ('ind_dela_fin_ult1', 'Deposits Long Term', 'deposit'),
    -- Investment (3 produtos)
    ('ind_fond_fin_ult1', 'Funds', 'investment'),
    ('ind_valo_fin_ult1', 'Securities', 'investment'),
    ('ind_plan_fin_ult1', 'Pensions', 'investment'),
    -- Loan (2 produtos)
    ('ind_hip_fin_ult1', 'Mortgage', 'loan'),
    ('ind_pres_fin_ult1', 'Loans', 'loan'),
    -- Credit (2 produtos)
    ('ind_tjcr_fin_ult1', 'Credit Card', 'credit'),
    ('ind_aval_fin_ult1', 'Guarantees', 'credit'),
    -- Service (5 produtos)
    ('ind_cder_fin_ult1', 'Derivada Account', 'service'),
    ('ind_reca_fin_ult1', 'Taxes', 'service'),
    ('ind_nomina_ult1', 'Payroll', 'service'),
    ('ind_nom_pens_ult1', 'Pensions', 'service'),
    ('ind_recibo_ult1', 'Direct Debit', 'service')
ON CONFLICT (product_code) DO NOTHING;

-- 1.2 Tabela de Features por Cliente-Mês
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
    products_history_lag1 JSONB,
    products_history_lag2 JSONB,
    products_history_lag3 JSONB,
    products_trend_lag1_3 NUMERIC,
    cuenta_count INTEGER,
    deposito_count INTEGER,
    investimento_count INTEGER,
    emprestimo_count INTEGER,
    credito_count INTEGER,
    servico_count INTEGER,
    has_recent_activity BOOLEAN,
    months_since_first_product INTEGER,
    months_since_last_contract INTEGER,
    cuenta_months_inactive INTEGER,
    investimento_months_inactive INTEGER,
    emprestimo_months_inactive INTEGER,
    PRIMARY KEY (fecha_dato, ncodpers)
);

CREATE INDEX IF NOT EXISTS idx_customer_features_ncodpers ON production.customer_features(ncodpers);
CREATE INDEX IF NOT EXISTS idx_customer_features_fecha_dato ON production.customer_features(fecha_dato);

-- 1.3 Tabela de Treinamento
CREATE TABLE IF NOT EXISTS production.training_data (
    id SERIAL PRIMARY KEY,
    fecha_dato DATE NOT NULL,
    ncodpers BIGINT NOT NULL,
    product_code VARCHAR(50) NOT NULL,
    feature_vector JSONB NOT NULL,
    label INTEGER NOT NULL,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    UNIQUE(fecha_dato, ncodpers, product_code)
);

CREATE INDEX IF NOT EXISTS idx_training_fecha_dato ON production.training_data(fecha_dato);
CREATE INDEX IF NOT EXISTS idx_training_label ON production.training_data(label);
CREATE INDEX IF NOT EXISTS idx_training_product ON production.training_data(product_code);
CREATE INDEX IF NOT EXISTS idx_training_ncodpers ON production.training_data(ncodpers);

-- 1.4 Tabela de Validação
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

CREATE INDEX IF NOT EXISTS idx_validation_fecha_dato ON production.validation_data(fecha_dato);
CREATE INDEX IF NOT EXISTS idx_validation_label ON production.validation_data(label);
CREATE INDEX IF NOT EXISTS idx_validation_product ON production.validation_data(product_code);
CREATE INDEX IF NOT EXISTS idx_validation_ncodpers ON production.validation_data(ncodpers);