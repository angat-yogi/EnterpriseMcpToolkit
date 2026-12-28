INSERT INTO customers (
    full_name, email, date_of_birth, ssn
)
SELECT
    'Test Customer ' || i,
    'customer' || i || '@example.com',
    DATE '1980-01-01' + (i * 100),
    '000-00-' || LPAD(i::TEXT, 4, '0')
FROM generate_series(1, 100) AS i;

INSERT INTO policies (
    customer_id, policy_type, status
)
SELECT
    customer_id,
    'Supplemental Health',
    'Active'
FROM customers;

INSERT INTO claims (
    customer_id,
    policy_id,
    amount,
    status,
    secondary_diagnosis,
    submitted_at
)
SELECT
    ((i - 1) % 100) + 1,
    ((i - 1) % 100) + 1,
    ROUND((100 + RANDOM() * 4900)::NUMERIC, 2),
    'Processed',
    CASE
        WHEN i % 4 = 0 THEN NULL
        ELSE 'Synthetic Diagnosis'
    END,
    NOW() - ((1000 - i) * INTERVAL '10 minutes')
FROM generate_series(1, 1000) AS i;

-- Simulate a production regression.
UPDATE claims
SET status = 'Failed'
WHERE claim_id > 500
AND secondary_diagnosis IS NULL;

INSERT INTO claim_processing_logs (
    claim_id,
    error_code,
    error_message,
    app_version,
    created_at
)
SELECT
    claim_id,
    CASE
        WHEN status = 'Failed' THEN 'ERR-4002'
        ELSE NULL
    END,
    CASE
        WHEN status = 'Failed'
        THEN 'Unexpected null value during validation'
        ELSE 'Claim processed successfully'
    END,
    CASE
        WHEN claim_id > 500 THEN '2.4.1'
        ELSE '2.4.0'
    END,
    submitted_at
FROM claims;
