-- SIMPLES: Copiar dados do staging para customer_features primeiro
-- Depois computar lags com update simples

-- Inserir todos os dados do staging para customer_features
INSERT INTO production.customer_features (
    fecha_dato, ncodpers, age, sexo, pais_residencia, segmento,
    ind_empleado, ind_actividad_cliente, renta, antiguedad, cod_prov, nomprov
)
SELECT 
    fecha_dato, ncodpers, age, sexo, pais_residencia, segmento,
    ind_empleado, ind_actividad_cliente, renta, antiguedad, cod_prov, nomprov
FROM staging.customer_data_raw
ON CONFLICT (fecha_dato, ncodpers) DO NOTHING;

-- Atualizar LAGs usando window functions
WITH lag_data AS (
    SELECT 
        fecha_dato,
        ncodpers,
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
         COALESCE(ind_nom_pens_ult1, 0) + COALESCE(ind_recibo_ult1, 0)) as total_products,
        ROW_NUMBER() OVER (PARTITION BY ncodpers ORDER BY fecha_dato) as rn
    FROM staging.customer_data_raw
)
UPDATE production.customer_features cf
SET 
    products_count_lag1 = lag1.total_products,
    products_count_lag2 = lag2.total_products,
    products_count_lag3 = lag3.total_products
FROM lag_data curr
LEFT JOIN lag_data lag1 ON lag1.ncodpers = curr.ncodpers AND lag1.rn = curr.rn - 1
LEFT JOIN lag_data lag2 ON lag2.ncodpers = curr.ncodpers AND lag2.rn = curr.rn - 2
LEFT JOIN lag_data lag3 ON lag3.ncodpers = curr.ncodpers AND lag3.rn = curr.rn - 3
WHERE cf.fecha_dato = curr.fecha_dato AND cf.ncodpers = curr.ncodpers
AND cf.products_count_lag1 IS NULL;