# Santander Product Recommendation

[![ .NET 10](https://img.shields.io/badge/.NET-10-blueviolet)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](https://opensource.org/licenses/MIT)
[![Docker](https://img.shields.io/badge/Docker-Compose-blue)](https://www.docker.com/)

Enterprise-grade product recommendation system for banking, implementing a two-stage recommendation pipeline with semantic search and machine learning ranking.

## Overview

This project implements a production-ready recommendation system for predicting and recommending banking products to Santander customers. It goes beyond basic ML tutorials to deliver a scalable, enterprise-level architecture using **.NET 10** and **PostgreSQL with pgvector**.

The system recommends 24 banking products including accounts, deposits, investments, loans, and credit services based on the [Santander Product Recommendation](https://www.kaggle.com/competitions/santander-product-recommendation/overview) competition dataset.

## Architecture

```
┌─────────────────────────────────────────────────────────────────────┐
│                        Recommendation Pipeline                      │
├─────────────────────────────────────────────────────────────────────┤
│                                                                     │
│  ┌──────────┐    ┌─────────────┐    ┌──────────┐    ┌───────────┐   │
│  │ Customer │───▶│  Feature    │───▶│Retrieval │───▶│  Ranking  │   │
│  │  Request │    │   Store     │    │(pgvector)│    │ (ML.NET)  │   │
│  └──────────┘    └─────────────┘    └──────────┘    └─-─────────┘   │
│                                              │           │          │
│                                              ▼           ▼          │
│                                        ┌──────────────────────────┐ │
│                                        │      Gatekeeper          │ │
│                                        │  • Deduplication         │ │
│                                        │  • Compliance            │ │
│                                        │  • Eligibility           │ │
│                                        └──────────────────────────┘ │
│                                                     │               │
│                                                     ▼               │
│                                        ┌──────────────────────────┐ │
│                                        │   Recommendations        │ │
│                                        │   (Top-7 Products)       │ │
│                                        └──────────────────────────┘ │
└─────────────────────────────────────────────────────────────────────┘

Stage 1 - Retrieval: pgvector ANN search → 50 candidates (<50ms)
Stage 2 - Ranking:  ML.NET model → probability score
```

## Tech Stack

| Component | Technology |
|-----------|------------|
| Framework | .NET 10 |
| Language | C# 12 |
| Database | PostgreSQL 16 + pgvector |
| ML Engine | ML.NET (LightGBM/FastTree) |
| Container | Docker Compose |
| Data Processing | CsvHelper, Npgsql Binary Copy |

## Quick Start

```bash
# Clone and navigate to project
cd SantanderProductRecommendation

# Start all services (API, PostgreSQL, PgAdmin)
docker-compose up -d

# Access the API
curl http://localhost:8080

# View PgAdmin (optional)
# http://localhost:5050 - admin@admin.com / admin
```

## Key Features

- **Two-Stage Recommendation**: Semantic retrieval + ML ranking for accurate predictions
- **Vector Search**: pgvector HNSW indexes for fast similarity search (<50ms)
- **Feature Engineering**: Historical lag features with time-travel logic to prevent data leakage
- **Background Processing**: Async CSV ingestion with progress tracking
- **Gatekeeper Policies**: Business rules for deduplication, compliance, and eligibility
- **Feedback Loop**: Event capture for continuous model improvement

## API Endpoints

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/v1/data-ingestion/upload` | Upload CSV data for processing |
| GET | `/api/v1/data-ingestion/jobs/{id}` | Get job status |
| GET | `/api/v1/recommendations/{customerId}` | Get product recommendations |
| GET | `/health` | Health check |

For full API documentation, access Swagger at `/swagger` when running.

## Database Schema

```
staging.customer_data_raw     - Raw ingested data from CSV
production.customer_features - Engineered features (lags, trends)
production.training_data    - Training datasets with labels
production.product_list    - Reference of 24 products
```

See [`recommendation_system_planning.md`](./SantanderProductRecommendation/recommendation_system_planning.md) for complete schema definitions.

## Development Roadmap

| Phase | Feature | Status |
|-------|---------|--------|
| 1 | Data Engineering & ETL | ✅ Complete |
| 2 | Feature Engineering | 🔄 In Progress |
| 3 | Vector Store & Embeddings | ⏳ Planned |
| 4 | Retrieval (ANN Search) | ⏳ Planned |
| 5 | ML.NET Ranking Model | ⏳ Planned |
| 6 | API & Gatekeeper | ⏳ Planned |
| 7 | Feedback Loop & Observability | ⏳ Planned |

See [`recommendation_system_planning.md`](./SantanderProductRecommendation/recommendation_system_planning.md) for detailed implementation plan.

## Documentation

| Document | Description |
|----------|-------------|
| 📖 [Planning Doc](./SantanderProductRecommendation/recommendation_system_planning.md) | Full technical specification |
| 🐳 [Docker Compose](./docker-compose.yml) | Environment setup |
| 💾 [Database Schema](./scripts/init-postgres.sql) | PostgreSQL initialization |

## License

MIT License