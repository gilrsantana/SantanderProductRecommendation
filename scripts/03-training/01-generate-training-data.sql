-- Script para Gerar Dados de Treinamento (training_data)
-- Gera registros para cada combinação cliente-mês-produto
-- execution: psql -U admin -d santander_recommendation -f scripts/generate-training-data.sql

-- Parametros: Definir periodo desejado
-- Este script gera training_data para meses 2015-01 e 2015-02 (exemplo)

-- 1. Limpar dados existentes (opcional)
-- DELETE FROM production.training_data WHERE fecha_dato BETWEEN '2015-01-28' AND '2015-02-28';

-- 2. Gerar training_data para cada mes
-- Para cada cliente em cada mes, gerar uma linha para CADA um dos 24 produtos

INSERT INTO production.training_data (fecha_dato, ncodpers, product_code, feature_vector, label)
SELECT 
    c.fecha_dato,
    c.ncodpers,
    pl.product_code,
    jsonb_build_object(
        'age', COALESCE(c.age, 0),
        'sexo', COALESCE(c.sexo, ''),
        'segmento', COALESCE(c.segmento, ''),
        'ind_actividad_cliente', COALESCE(c.ind_actividad_cliente, 0),
        'renta', COALESCE(c.renta, 0),
        'products_count_lag1', COALESCE(cf.products_count_lag1, 0),
        'products_trend_lag1_3', COALESCE(cf.products_trend_lag1_3, 0)
    ) as feature_vector,
    -- Label: 1 se o produto foi contratado neste mes, 0 caso contrario
    CASE 
        WHEN c.ncodpers = cf.ncodpers THEN 1 
        ELSE 0 
    END as label
FROM (
    -- Selecionar clientes distintos por mes
    SELECT DISTINCT fecha_dato, ncodpers, age, sexo, segmento, ind_actividad_cliente, renta
    FROM staging.customer_data_raw
    WHERE fecha_dato IN ('2015-01-28', '2015-02-28')
) c
CROSS JOIN production.product_list pl
LEFT JOIN production.customer_features cf 
    ON cf.ncodpers = c.ncodpers AND cf.fecha_dato = c.fecha_dato
WHERE pl.is_active = TRUE
ON CONFLICT (fecha_dato, ncodpers, product_code) DO NOTHING;

-- Verificar count
SELECT COUNT(*) as total_training_records, 
       COUNT(DISTINCT ncodpers) as unique_customers,
       COUNT(DISTINCT fecha_dato) as months
FROM production.training_data;