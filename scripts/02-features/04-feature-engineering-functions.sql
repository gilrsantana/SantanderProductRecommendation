-- Feature Engineering - Funções de Processamento
-- ============================================================================
-- FUNÇÕES SQL
-- ============================================================================

-- 2.1 Função: Calcular Target (Produto Novo)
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
    v_prev_month := p_fecha_dato - INTERVAL '1 month';

    EXECUTE format(
        'SELECT %I FROM staging.customer_data_raw WHERE ncodpers = $1 AND fecha_dato = $2',
        p_product_code
    ) INTO v_has_now USING p_ncodpers, p_fecha_dato;

    EXECUTE format(
        'SELECT %I FROM staging.customer_data_raw WHERE ncodpers = $1 AND fecha_dato = $2',
        p_product_code
    ) INTO v_had_before USING p_ncodpers, v_prev_month;

    IF v_has_now = 1 AND (v_had_before IS NULL OR v_had_before = 0) THEN
        RETURN 1;
    END IF;

    RETURN 0;
END;
$$ LANGUAGE plpgsql;

-- 2.2 Função: Gerar Features Históricas (LAG)
CREATE OR REPLACE FUNCTION production.generate_lag_features()
RETURNS void AS $$
BEGIN
    -- 1. Contagem de produtos nos últimos 3 meses
    WITH product_counts AS (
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
             COALESCE(ind_nom_pens_ult1, 0) + COALESCE(ind_recibo_ult1, 0)) as total_products
        FROM staging.customer_data_raw
    )
    INSERT INTO production.customer_features (
        fecha_dato, ncodpers, products_count_lag1, products_count_lag2, products_count_lag3
    )
    SELECT
        curr.fecha_dato,
        curr.ncodpers,
        LAG(curr.total_products, 1) OVER (PARTITION BY curr.ncodpers ORDER BY curr.fecha_dato),
        LAG(curr.total_products, 2) OVER (PARTITION BY curr.ncodpers ORDER BY curr.fecha_dato),
        LAG(curr.total_products, 3) OVER (PARTITION BY curr.ncodpers ORDER BY curr.fecha_dato)
    FROM product_counts curr
    ON CONFLICT (fecha_dato, ncodpers) DO UPDATE SET
        products_count_lag1 = EXCLUDED.products_count_lag1,
        products_count_lag2 = EXCLUDED.products_count_lag2,
        products_count_lag3 = EXCLUDED.products_count_lag3;

    -- 2. Features demográficas (copiar do staging)
    UPDATE production.customer_features cf
    SET 
        age = s.age,
        sexo = s.sexo,
        pais_residencia = s.pais_residencia,
        segmento = s.segmento,
        ind_empleado = s.ind_empleado,
        ind_actividad_cliente = s.ind_actividad_cliente,
        renta = s.renta,
        antiguedad = s.antiguedad,
        cod_prov = s.cod_prov,
        nomprov = s.nomprov
    FROM staging.customer_data_raw s
    WHERE cf.ncodpers = s.ncodpers AND cf.fecha_dato = s.fecha_dato
    AND cf.age IS NULL;

    -- 3. Contagem por categoria
    WITH category_counts AS (
        SELECT
            fecha_dato,
            ncodpers,
            (COALESCE(ind_ahor_fin_ult1, 0) + COALESCE(ind_cco_fin_ult1, 0) +
             COALESCE(ind_cno_fin_ult1, 0) + COALESCE(ind_ctju_fin_ult1, 0) +
             COALESCE(ind_ctma_fin_ult1, 0) + COALESCE(ind_ctop_fin_ult1, 0) +
             COALESCE(ind_ctpp_fin_ult1, 0) + COALESCE(ind_ecue_fin_ult1, 0) +
             COALESCE(ind_viv_fin_ult1, 0)) as cuenta_count,
            (COALESCE(ind_deco_fin_ult1, 0) + COALESCE(ind_deme_fin_ult1, 0) +
             COALESCE(ind_dela_fin_ult1, 0)) as deposito_count,
            (COALESCE(ind_fond_fin_ult1, 0) + COALESCE(ind_valo_fin_ult1, 0) +
             COALESCE(ind_plan_fin_ult1, 0)) as investimento_count,
            (COALESCE(ind_hip_fin_ult1, 0) + COALESCE(ind_pres_fin_ult1, 0)) as emprestimo_count,
            (COALESCE(ind_tjcr_fin_ult1, 0) + COALESCE(ind_aval_fin_ult1, 0)) as credito_count,
            (COALESCE(ind_cder_fin_ult1, 0) + COALESCE(ind_reca_fin_ult1, 0) +
             COALESCE(ind_nomina_ult1, 0) + COALESCE(ind_nom_pens_ult1, 0) +
             COALESCE(ind_recibo_ult1, 0)) as servico_count
        FROM staging.customer_data_raw
    )
    UPDATE production.customer_features cf
    SET 
        cuenta_count = cc.cuenta_count,
        deposito_count = cc.deposito_count,
        investimento_count = cc.investimento_count,
        emprestimo_count = cc.emprestimo_count,
        credito_count = cc.credito_count,
        servico_count = cc.servico_count
    FROM category_counts cc
    WHERE cf.ncodpers = cc.ncodpers AND cf.fecha_dato = cc.fecha_dato
    AND cf.cuenta_count IS NULL;

    -- 4. Tendência (média dos últimos 3 meses)
    UPDATE production.customer_features cf
    SET products_trend_lag1_3 = (
        SELECT AVG(total_products)::NUMERIC
        FROM (
            SELECT total_products,
                   ROW_NUMBER() OVER (ORDER BY fecha_dato DESC) as rn
            FROM staging.customer_data_raw
            WHERE ncodpers = cf.ncodpers
              AND fecha_dato < cf.fecha_dato
            ORDER BY fecha_dato DESC
            LIMIT 3
        ) sub
        WHERE rn <= 3
    )
    WHERE cf.products_trend_lag1_3 IS NULL;
END;
$$ LANGUAGE plpgsql;