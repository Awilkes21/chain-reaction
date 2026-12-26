-- Runs only at first creation of the Compose database. The service never
-- receives the PostgreSQL admin password.
\getenv app_password CHAIN_DB_PASSWORD
CREATE ROLE chain_collector LOGIN PASSWORD :'app_password';
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE, CREATE ON SCHEMA public TO chain_collector;
