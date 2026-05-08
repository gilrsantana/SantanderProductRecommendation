CREATE TABLE IF NOT EXISTS audit.feature_jobs (
    job_id UUID PRIMARY KEY,
    type VARCHAR(50) NOT NULL,
    start_date DATE NOT NULL,
    end_date DATE NOT NULL,
    status VARCHAR(20) NOT NULL,
    total_records INTEGER DEFAULT 0,
    processed_records INTEGER DEFAULT 0,
    failed_records INTEGER DEFAULT 0,
    batch_size INTEGER DEFAULT 10000,
    current_month VARCHAR(10) DEFAULT '',
    started_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    completed_at TIMESTAMP,
    error_message TEXT
);

CREATE INDEX IF NOT EXISTS idx_feature_jobs_status ON audit.feature_jobs(status);
CREATE INDEX IF NOT EXISTS idx_feature_jobs_started ON audit.feature_jobs(started_at);