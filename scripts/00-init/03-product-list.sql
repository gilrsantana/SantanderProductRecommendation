-- Tabela de Reference dos 24 Produtos Santander
-- Baseado na documentação oficial do Kaggle: https://www.kaggle.com/c/santander-product-recommendation

-- 1. Criar tabela de produtos
CREATE TABLE IF NOT EXISTS production.product_list (
    product_code VARCHAR(50) PRIMARY KEY,
    product_name VARCHAR(100),
    category VARCHAR(50),
    is_active BOOLEAN DEFAULT TRUE,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

-- 2. Inserir os 24 produtos do dataset Santander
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

-- Verificar dados
SELECT product_code, product_name, category FROM production.product_list ORDER BY category, product_name;