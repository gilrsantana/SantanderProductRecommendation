-- Script para Gerar Dados de Validacao (validation_data)
--execution: psql -U admin -d santander_recommendation -f scripts/generate-validation-data.sql

-- Parametros: Definir periodo de validacao diferentes do training
-- Este script gera validation_data para mes 2015-03 (periodo diferente do training)

-- 1. Limpar dados existentes (opcional)
-- DELETE FROM production.validation_data WHERE fecha_dato = '2015-03-28';

-- 2. Gerar validation_data para cada cliente do mes
-- Para cada cliente no mes, gerar uma linha para CADA um dos 24 produtos

INSERT INTO production.validation_data (fecha_dato, ncodpers, product_code, feature_vector, label)
SELECT 
    c.fecha_dato,
    c.ncodpers,
    pl.product_code,
    jsonb_build_object(
        'age', COALESCE(c.age, 0),
        'sexo', COALESCE(c.sexo, ''),
        'segmento', COALESCE(c.segmento, ''),
        'ind_actividad_cliente', COALESCE(c.ind_actividad_cliente, 0),
        'renta', COALESCE(c.renta, 0)
    ) as feature_vector,
    0 as label
FROM (
    -- Selecionar clientes distintos do mes de validacao
    SELECT DISTINCT fecha_dato, ncodpers, age, sexo, segmento, ind_actividad_cliente, renta
    FROM staging.customer_data_raw
    WHERE fecha_dato = '2015-03-28'
    -- Para testes, limitar numero de clientes (remover LIMIT para todos os clientes)
    LIMIT 50000
) c
CROSS JOIN production.product_list pl
WHERE pl.is_active = TRUE
ON CONFLICT (fecha_dato, ncodpers, product_code) DO NOTHING;

-- Verificar count
SELECT COUNT(*) as total_validation_records, 
       COUNT(DISTINCT ncodpers) as unique_customers
FROM production.validation_data;