-- Tabela de Features simplificada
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
    PRIMARY KEY (fecha_dato, ncodpers)
);

CREATE INDEX IF NOT EXISTS idx_cf_ncodpers ON production.customer_features(ncodpers);
CREATE INDEX IF NOT EXISTS idx_cf_fecha_dato ON production.customer_features(fecha_dato);