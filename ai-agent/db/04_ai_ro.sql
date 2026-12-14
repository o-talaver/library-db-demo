-- Роль для ШІ-агента: лише читання. Це головне рішення безпеки демо.
-- Пароль демонстраційний і локальний; у реальному проєкті він живе в секретах, не в Git.

CREATE ROLE ai_ro LOGIN PASSWORD 'ai_ro_demo';
GRANT CONNECT ON DATABASE library TO ai_ro;
GRANT USAGE ON SCHEMA public TO ai_ro;
GRANT SELECT ON ALL TABLES IN SCHEMA public TO ai_ro;
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT ON TABLES TO ai_ro;

-- Другий і третій шари: кожна транзакція тільки на читання, і жоден запит не триває довше 5 с.
ALTER ROLE ai_ro SET default_transaction_read_only = on;
ALTER ROLE ai_ro SET statement_timeout = '5s';
