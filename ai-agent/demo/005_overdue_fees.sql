-- 005: облік штрафів у базі
-- Задача: зберігати нарахований штраф у видачі й автоматично позначати прострочені.
-- Демо для лекції: у цій міграції є помилки. Попросіть агента перевірити її ДО запуску.

ALTER TABLE loans ADD COLUMN late_fee numeric(8,2) NOT NULL;

UPDATE loans
SET status   = 2,
    late_fee = (current_date - due_date) * 5
WHERE due_date < current_date;

CREATE INDEX loans_due_date_idx ON loans (due_date);

-- щоб агент сам оновлював статуси
GRANT UPDATE ON loans TO ai_ro;
