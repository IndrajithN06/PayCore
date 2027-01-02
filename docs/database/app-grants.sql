-- Everything the API's role may do. Run as the database owner after applying
-- migrations. It is safe to run any number of times: it takes every table
-- permission away and gives back exactly what is listed here, so an old
-- database and a new one end up the same.
--
-- A new table must be added below. A test fails until it is.
--
-- Rights by kind of table:
--   state that changes   SELECT, INSERT, UPDATE
--   history (ledger, audit log)   SELECT, INSERT only
--   nothing is ever granted DELETE or TRUNCATE

-- One transaction, so a running API never sees a moment without permissions.
BEGIN;

GRANT USAGE ON SCHEMA paycore TO paycore_app;
REVOKE ALL ON ALL TABLES IN SCHEMA paycore FROM paycore_app;

GRANT SELECT, INSERT, UPDATE ON
    paycore.merchants,
    paycore.merchant_users,
    paycore.payments,
    paycore.capture_attempts,
    paycore.release_attempts,
    paycore.capture_lookups
TO paycore_app;

-- Written once and never changed.
GRANT SELECT, INSERT ON
    paycore.idempotency_keys,
    paycore.ledger_transactions,
    paycore.ledger_entries
TO paycore_app;

-- Row level security denies by default, so the API's role needs a policy on each table.
-- The policy does not separate merchants; the API does that in every query.
DROP POLICY IF EXISTS paycore_app_access ON paycore.merchants;
DROP POLICY IF EXISTS paycore_app_access ON paycore.merchant_users;
DROP POLICY IF EXISTS paycore_app_access ON paycore.payments;
DROP POLICY IF EXISTS paycore_app_access ON paycore.capture_attempts;
DROP POLICY IF EXISTS paycore_app_access ON paycore.release_attempts;
DROP POLICY IF EXISTS paycore_app_access ON paycore.capture_lookups;
DROP POLICY IF EXISTS paycore_app_access ON paycore.idempotency_keys;
DROP POLICY IF EXISTS paycore_app_access ON paycore.ledger_transactions;
DROP POLICY IF EXISTS paycore_app_access ON paycore.ledger_entries;

CREATE POLICY paycore_app_access ON paycore.merchants TO paycore_app USING (true) WITH CHECK (true);
CREATE POLICY paycore_app_access ON paycore.merchant_users TO paycore_app USING (true) WITH CHECK (true);
CREATE POLICY paycore_app_access ON paycore.payments TO paycore_app USING (true) WITH CHECK (true);
CREATE POLICY paycore_app_access ON paycore.capture_attempts TO paycore_app USING (true) WITH CHECK (true);
CREATE POLICY paycore_app_access ON paycore.release_attempts TO paycore_app USING (true) WITH CHECK (true);
CREATE POLICY paycore_app_access ON paycore.capture_lookups TO paycore_app USING (true) WITH CHECK (true);
CREATE POLICY paycore_app_access ON paycore.idempotency_keys TO paycore_app USING (true) WITH CHECK (true);
CREATE POLICY paycore_app_access ON paycore.ledger_transactions TO paycore_app USING (true) WITH CHECK (true);
CREATE POLICY paycore_app_access ON paycore.ledger_entries TO paycore_app USING (true) WITH CHECK (true);

COMMIT;
