-- Run once per database server, as the database owner (Supabase: SQL editor).
-- It only creates the login the API connects with. What that login may do is in
-- app-grants.sql, which you run next and again after every migration.
--
-- Replace CHANGE_ME with a long random password first. Do not commit the edited file.

CREATE ROLE paycore_app LOGIN PASSWORD 'CHANGE_ME' NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS;
