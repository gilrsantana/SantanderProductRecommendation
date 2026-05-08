-- Feature Engineering - Processamento Otimizado
-- ============================================================================
-- GERAR LAG FEATURES EM CHUNKS (POR MÊS)
-- ============================================================================

-- Gerar features para um mês específico
CREATE OR REPLACE FUNCTION production.generate_lag_for_month(p_target_month DATE)
RETURNS void AS $$
BEGIN
    -- 1. Inserir dados do mês com LAGs
    INSERT INTO production.customer_features (
        fecha_dato, ncodpers, age, sexo, pais_residencia, segmento,
        ind_empleado, ind_actividad_cliente, ruta, antiguedad, cod_prov, nomprov,
        products_count_lag1, products_count_lag2, products_count_lag3
    )
    SELECT
        c.fecha_dato,
        c.ncodpers,
        c.age,
        c.sexo,
        c.pais_residencia,
        c.segmento,
        c.ind_empleado,
        c.ind_actividad_cliente,
        c.renta,
        c.antiguedad,
        c.cod_prov,
        c.nomprov,
        -- LAG1: mês anterior
        LAG((SELECT COUNT(*) FROM staging.customer_data_raw s2 
             WHERE s2.ncodpers = c.ncodpers AND s2.fecha_dato = c.fecha_dato - INTERVAL '1 month'
               AND (s2.ind_ahor_fin_ult1 = 1 OR s2.ind_cco_fin_ult1 = 1 OR s2.ind_cno_fin_ult1 = 1 OR s2.ind_ctju_fin_ult1 = 1 OR s2.ind_ctma_fin_ult1 = 1 OR s2.ind_ctop_fin_ult1 = 1 OR s2.ind_ctpp_fin_ult1 = 1 OR s2.ind_ecue_fin_ult1 = 1 OR s2.ind_viv_fin_ult1 = 1 OR s2.ind_deco_fin_ult1 = 1 OR s2.ind_deme_fin_ult1 = 1 OR s2.ind_dela_fin_ult1 = 1 OR s2.ind_fond_fin_ult1 = 1 OR s2.ind_valo_fin_ult1 = 1 OR s2.ind_plan_fin_ult1 = 1 OR s2.ind_hip_fin_ult1 = 1 OR s2.ind_pres_fin_ult1 = 1 OR s2.ind_tjcr_fin_ult1 = 1 OR s2.ind_aval_fin_ult1 = 1 OR s2.ind_cder_fin_ult1 = 1 OR s2.ind_reca_fin_ult1 = 1 OR s2.ind_nomina_ult1 = 1 OR s2.ind_nom_pens_ult1 = 1 OR s2.ind_recibo_ult1 = 1)), 1) OVER (PARTITION BY c.ncodpers ORDER BY c.fecha_dato),
        -- LAG2: 2 meses antes
        LAG((SELECT COUNT(*) FROM staging.customer_data_raw s2 
             WHERE s2.ncodpers = c.ncodpers AND s2.fecha_dato = c.fecha_dato - INTERVAL '1 month'
               AND (s2.ind_ahor_fin_ult1 = 1 OR s2.ind_cco_fin_ult1 = 1 OR s2.ind_cno_fin_ult1 = 1 OR s2.ind_ctju_fin_ult1 = 1 OR s2.ind_ctma_fin_ult1 = 1 OR s2.ind_ctop_fin_ult1 = 1 OR s2.ind_ctpp_fin_ult1 = 1 OR s2.ind_ecue_fin_ult1 = 1 OR s2.ind_viv_fin_ult1 = 1 OR s2.ind_deco_fin_ult1 = 1 OR s2.ind_deme_fin_ult1 = 1 OR s2.ind_dela_fin_ult1 = 1 OR s2.ind_fond_fin_ult1 = 1 OR s2.ind_valo_fin_ult1 = 1 OR s2.ind_plan_fin_ult1 = 1 OR s2.ind_hip_fin_ult1 = 1 OR s2.ind_pres_fin_ult1 = 1 OR s2.ind_tjcr_fin_ult1 = 1 OR s2.ind_aval_fin_ult1 = 1 OR s2.ind_cder_fin_ult1 = 1 OR s2.ind_reca_fin_ult1 = 1 OR s2.ind_nomina_ult1 = 1 OR s2.ind_nom_pens_ult1 = 1 OR s2.ind_recibo_ult1 = 1)), 2) OVER (PARTITION BY c.ncodpers ORDER BY c.fecha_dato),
        -- LAG3: 3 meses antes
        LAG((SELECT COUNT(*) FROM staging.customer_data_raw s2 
             WHERE s2.ncodpers = c.ncodpers AND s2.fecha_dato = c.fecha_dato - INTERVAL '1 month'
               AND (s2.ind_ahor_fin_ult1 = 1 OR s2.ind_cco_fin_ult1 = 1 OR s2.ind_cno_fin_ult1 = 1 OR s2.ind_ctju_fin_ult1 = 1 OR s2.ind_ctma_fin_ult1 = 1 OR s2.ind_ctop_fin_ult1 = 1 OR s2.ind_ctpp_fin_ult1 = 1 OR s2.ind_ecue_fin_ult1 = 1 OR s2.ind_viv_fin_ult1 = 1 OR s2.ind_deco_fin_ult1 = 1 OR s2.ind_deme_fin_ult1 = 1 OR s2.ind_dela_fin_ult1 = 1 OR s2.ind_fond_fin_ult1 = 1 OR s2.ind_valo_fin_ult1 = 1 OR s2.ind_plan_fin_ult1 = 1 OR s2.ind_hip_fin_ult1 = 1 OR s2.ind_pres_fin_ult1 = 1 OR s2.ind_tjcr_fin_ult1 = 1 OR s2.ind_aval_fin_ult1 = 1 OR s2.ind_cder_fin_ult1 = 1 OR s2.ind_reca_fin_ult1 = 1 OR s2.ind_nomina_ult1 = 1 OR s2.ind_nom_pens_ult1 = 1 OR s2.ind_recibo_ult1 = 1)), 3) OVER (PARTITION BY c.ncodpers ORDER BY c.fecha_dato)
    FROM staging.customer_data_raw c
    WHERE c.fecha_dato = p_target_month
    ON CONFLICT (fecha_dato, ncodpers) DO NOTHING;
END;
$$ LANGUAGE plpgsql;