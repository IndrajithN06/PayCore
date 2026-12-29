-- Run once, as the database owner (Supabase SQL editor), after applying the migrations.
-- The API then connects as this role, which can read and write its own tables and
-- nothing else. It cannot delete rows, create tables or read Supabase's auth schema.
--
-- Replace CHANGE_ME with a long random password first. Do not commit the edited file.

CREATE ROLE paycore_app LOGIN PASSWORD 'CHANGE_ME' NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS;

GRANT USAGE ON SCHEMA paycore TO paycore_app;

GRANT SELECT, INSERT, UPDATE ON
    paycore.merchants,
    paycore.merchant_users,
    paycore.payments,
    paycore.capture_attempts,
    paycore.release_attempts,
    paycore.capture_lookups
TO paycore_app;

-- Row level security denies by default, so the API's role needs a policy on each table.
-- The policy does not separate merchants; the API does that in every query.
CREATE POLICY paycore_app_access ON paycore.merchants TO paycore_app USING (true) WITH CHECK (true);
CREATE POLICY paycore_app_access ON paycore.merchant_users TO paycore_app USING (true) WITH CHECK (true);
CREATE POLICY paycore_app_access ON paycore.payments TO paycore_app USING (true) WITH CHECK (true);
CREATE POLICY paycore_app_access ON paycore.capture_attempts TO paycore_app USING (true) WITH CHECK (true);
CREATE POLICY paycore_app_access ON paycore.release_attempts TO paycore_app USING (true) WITH CHECK (true);
CREATE POLICY paycore_app_access ON paycore.capture_lookups TO paycore_app USING (true) WITH CHECK (true);
