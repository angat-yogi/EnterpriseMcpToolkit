CREATE TABLE customers (
    customer_id SERIAL PRIMARY KEY,
    full_name VARCHAR(100) NOT NULL,
    email VARCHAR(150) NOT NULL,
    date_of_birth DATE,
    ssn VARCHAR(11)
);

CREATE TABLE policies (
    policy_id SERIAL PRIMARY KEY,
    customer_id INT NOT NULL REFERENCES customers(customer_id),
    policy_type VARCHAR(50),
    status VARCHAR(20)
);

CREATE TABLE claims (
    claim_id SERIAL PRIMARY KEY,
    customer_id INT NOT NULL REFERENCES customers(customer_id),
    policy_id INT NOT NULL REFERENCES policies(policy_id),
    amount NUMERIC(12,2),
    status VARCHAR(20),
    secondary_diagnosis VARCHAR(100),
    submitted_at TIMESTAMPTZ DEFAULT NOW()
);

CREATE TABLE claim_processing_logs (
    log_id SERIAL PRIMARY KEY,
    claim_id INT NOT NULL REFERENCES claims(claim_id),
    error_code VARCHAR(50),
    error_message TEXT,
    app_version VARCHAR(20),
    created_at TIMESTAMPTZ DEFAULT NOW()
);
