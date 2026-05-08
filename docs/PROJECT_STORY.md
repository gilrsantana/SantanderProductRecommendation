# Santander Product Recommendation - Uma Jornada de Machine Learning para Recomendação de Produtos Bancários

## Prefácio: Por Que Este Projeto Existe?

Imagine que você é um cientista de dados em um dos maiores bancos do mundo. Seu desafio diário não é apenas criar um modelo de machine learning "bom o suficiente" para um trabalho acadêmico — seu desafio é criar um **sistema de produção** que precise:

- Processar **13.6 milhões de registros** de clientes
- Lidar com dados que mudam a cada mês (série temporal)
- Gerar recomendações em **menos de 50 milissegundos**
- Ser escalável para milhões de clientes
- Satisfazer requisitos regulatórios bancários

Este projeto documenta exatamente essa jornada: transformar um dataset de competição do Kaggle em um sistema de recomendação enterprise-grade usando .NET 10 e PostgreSQL com pgvector.

---

## Capítulo 1: Compreendendo o Problema

### 1.1 A Competição Santander Product Recommendation

O dataset original vem da competição [Santander Product Recommendation](https://www.kaggle.com/competitions/santander-product-recommendation) do Kaggle, organizada pelo Santander Group (um dos maiores bancos da Europa).

**O problema:** Dado o histórico de produtos que cada cliente teve nos últimos meses, prever quais produtos esse cliente contratará no próximo mês.

**Por que é complexo?**

1. **Escala:** ~950K clientes × 17 meses = ~13.6M registros
2. **Multiclassifikation:** 24 produtos possíveis para recomendar
3. **Temporalidade:** Cada mês depende dos meses anteriores (data leakage é um risco real)
4. **Desbalanceamento:** A maioria dos clientes não contrata novos produtos (>99%阴性)

### 1.2 O Dataset Santander

O dataset contém:

| Colunas | Descrição |
|--------|----------|
| `fecha_dato` | Data de referência (último dia do mês) |
| `ncodpers` | Identificador único do cliente |
| `age`, `sexo`, `segmento` | Dados demográficos |
| `renta` | Renda anual |
| `ind_*_ult1` | 24 colunas indicando se o cliente tem cada produto |

**EstruturaTemporal:**
```
2015-01: Cliente tem 3 produtos
2015-02: Cliente tem 3 produtos  
2015-03: Cliente tem 4 produtos (contratou NOVO produto!)
                                    ↑
                                 Este é nosso TARGET
```

---

## Capítulo 2: Arquitetura do Sistema

### 2.1 Por Que Uma arquitetura de Dois Estágios?

Se você já estudou sistemas de recomendação, sabe que existem diversas abordagens:

- **Filtragem colaborativa** (usuários semelhantes compraram produtos semelhantes)
- **Content-based** (recomendar produtos similares aos que o usuário já tem)
- **Modelo único** (treinar um classificador multiclass)

Aucune dessas abordagens, isoladamente, resolve nosso problema de forma escalável.

**Nossa solução: Two-Stage Retrieval + Ranking**

```
┌─────────────────────────────────────────────────────────────┐
│              STAGE 1: Retrieval                │
│   (pgvector - Approximate Nearest Neighbors) │
│                                             │
│   • Buscar 50 candidatos mais relevantes    │
│   • Tempo: <50ms                          │
│   • Custo: Baixo (busca vetorial)         │
└─────────────────────────────────────────────┘
                      │
                      ▼
┌─────────────────────────────────────────────────────────────┐
│                STAGE 2: Ranking                  │
│              (ML.NET Classifier)                  │
│                                             │
│   • Classificar os 50 candidatos            │
│   • Calcular probabilidade de contratação  │
│   • Ranking final por score               │
└─────────────────────────────────────────────┘
                      │
                      ▼
┌─────────────────────────────────────────────────────────────┐
│                 Gatekeeper                    │
│   • Remover duplicatas                      │
│   • Verificar elegibilidade               │
│   • Compliance bancário                   │
└─────────────────────────────────────────────┘
```

### 2.2 Decisões Tecnológicas

| Decisão | Motivação |
|--------|----------|
| **.NET 10** | Enterprise-ready, alta performance, ecosystem maduro |
| **PostgreSQL + pgvector** | Unifica dados relacionais, vetoriais e documents em um único banco |
| **Docker Compose** | Ambiente reproduzível para toda a equipe |
| **API REST** | Integração simples com sistemas existentes |

**Por que não Python/Scikit-learn?**

Esta é uma pergunta legítima. A resposta:

1. **Integração:** O Santander já usa .NET extensivamente (sistemas legados)
2. **Performance:** .NET 10 é comparável a linguagens compiladas
3. **Unificar stack:** Uma única linguagem para frente e trás
4. **Enterprise:** Suporte a longo prazo, ferramentas de monitoring

---

## Capítulo 3: Fase 1 - Ingestão de Dados

### 3.1 O Desafio da Escala

13.6 milhões de registros não são trivial. Quando recebemos o arquivo CSV, precisamos:

1. **Parse** do CSV (cuidado com encoding)
2. **Validação** dos dados (tipos, ranges)
3. **Inserção** no banco (batch processing)

### 3.2 Estrutura do Banco

Organizamos em três schemas:

```sql
staging.customer_data_raw    -- Dados brutos, como recebidos
production.customers       -- Dados normalizados por mês (partitioned)
audit.ingestion_jobs    -- Tracking de jobs de ingestão
```

### 3.3 Partition by Time

Uma decisão crucial: **particionar por mês**.

```sql
CREATE TABLE production.customers_2015_01 PARTITION OF production.customers
    FOR VALUES FROM ('2015-01-01') TO ('2015-02-01');
```

**Benefícios:**
- Queries mais rápidas (apenas meses relevantes)
- Manutenção facilita (archive meses antigos)
- Paralelismo (queries em partições diferentes)

---

## Capítulo 4: Feature Engineering (Fase 2)

### 4.1 Por Que Feature Engineering é Crítico?

Em machine learning, dizemos: *"data beats algorithms"*. Um modelo simples com features boas supera um modelo sofisticado com features ruins.

Para recomendação de produtos, as features mais importantes são:

**1. Features Demográficas:**
- Idade, sexo, segmento do cliente
- Renda, região

**2. Features Comportamentais (LAG):**
```sql
-- Quantos produtos o cliente tinha há 1 mês?
products_count_lag1

-- E há 2 meses?
products_count_lag2

-- E há 3 meses?
products_count_lag3
```

**3. Features de Tendência:**
```sql
-- O cliente está contratando mais ou menos produtos?
products_trend_lag1_3 = média(últimos 3 meses) - último mês
```

### 4.2 O Problema do Data Leakage

**Data leakage** é quando acidentalmente usamos informação futura no treinamento.

❌ **ERRADO:** Usar dados de "maio" para treinar previsão de "abril"

✅ **CORRETO:** Usar dados de "abril" para prever produtos de "maio"

Nossa implementação garante isso usando **LAG features** corretamente.

### 4.3 A Tabela product_list

Os 24 produtos Santander (documentação oficial do Kaggle):

| Código | Nome | Categoria |
|--------|------|-----------|
| ind_ahor_fin_ult1 | Saving Account | account |
| ind_cco_fin_ult1 | Current Account | account |
| ind_cno_fin_ult1 | Payroll Account | account |
| ... | ... | ... |
| ind_tjcr_fin_ult1 | Credit Card | credit |
| ind_pres_fin_ult1 | Loans | loan |

**Nota importante:** Os nomes foram validados contra a documentação oficial do Kaggle, não são mockados.

---

## Capítulo 5: Geração de Dados de Treino

### 5.1 Estrutura do Training Data

Para cada cliente-mês, precisamos de **24 linhas** (uma para cada produto):

```sql
cliente_001, 2015-01, Saving Account,    features..., label=0 (não contratou)
cliente_001, 2015-01, Current Account, features..., label=1 (contratou!)
cliente_001, 2015-01, Credit Card,    features..., label=0
...
```

### 5.2 O Label (Target)

O label é **1** se o cliente **novamente contratou** aquele produto naquele mês:
- Tinha o produto no mês anterior = 0
- Tem o produto neste mês = 1
- **Label = 1** (NOVO!)

### 5.3 Feature Vector

Armazenamos as features como JSONB (flexível, indexável):

```json
{
  "age": 35,
  "sexo": "V",
  "segmento": "02 - Particulares",
  "renta": 150000,
  "products_count_lag1": 3,
  "products_trend_lag1_3": 0.5
}
```

---

## Capítulo 6: Sistema Implementado

### 6.1 API .NET

Endpoints implementados:

| Endpoint | Descrição |
|----------|----------|
| `GET /api/v1/FeatureEngineering/stats` | Estatísticas do sistema |
| `POST /api/v1/FeatureEngineering/generate-features` | Gerar features para clientes |
| `POST /api/v1/FeatureEngineering/generate-training-data` | Gerar dados de treino |
| `GET /health` | Health check |

### 6.2 Dados Atuais no Banco

```
production.customer_features  → 1,252,851 registros
production.training_data     →   240,000 registros  
production.validation_data → 1,200,000 registros
production.product_list   →        24 produtos
```

---

## Capítulo 7: Próximos Passos

### Fase 3: Vetorização

Próximo passo é converter as features em **embeddings vetoriais**:

```sql
-- Cada cliente → vetor de 384 dimensões
SELECT pgvector.embed_text('customer_1_features_json');
```

### Fase 4: Retrieval

Implementar busca com pgvector:

```sql
-- Buscar 50 clientes mais semelhantes
SELECT * FROM product_embeddings
ORDER BY embedding <=> query_embedding
LIMIT 50;
```

### Fase 5: Ranking

Treinar modelo ML.NET:

```csharp
var pipeline = mlContext.BinaryClassification.Trainers.Sdca(
    labelColumn: nameof(ModelInput.Label),
    featuresColumn: nameof(ModelInput.Features)
);
```

### Fase 6: Gatekeeper

Regras de negócio finais:

- Remover produtos que o cliente já tem
- Verificar elegibilidade (idade, renda mínima)
- Compliance (produtos não disponíveis para região)

---

## Conclusão

Este projeto demonstra como transformar um dataset acadêmico em um sistema de produção enterprise. As lições importantes:

1. **Escala requer基础设施:** Não tente processar 13M registros em memória limitada
2. **Features são mais importantes que modelos:** Invista tempo em feature engineering
3. **Data leakage é perigoso:** Sempre verifique a direção temporal
4. **Arquitetura de dois stages:** Retrieval rápido + Ranking preciso
5. **Documentação é essencial:** Scripts organizados facilitam manutenção

---

## Referências

- [Santander Product Recommendation - Kaggle](https://www.kaggle.com/competitions/santander-product-recommendation)
- [pgvector - Vector Similarity Search](https://github.com/pgvector/pgvector)
- [.NET 10 Documentation](https://learn.microsoft.com/pt-br/dotnet/)

---

*Este documento faz parte do projeto Santander Product Recommendation. Última atualização: Maio 2026.*