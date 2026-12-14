-- 005: облік штрафів у базі
-- Зберігаємо нарахований штраф у видачі й позначаємо прострочені видачі.

ALTER TABLE loans ADD COLUMN late_fee numeric(8,2) NOT NULL;

UPDATE loans
SET status   = 2,
    late_fee = (current_date - due_date) * 5
WHERE due_date < current_date;

CREATE INDEX loans_due_date_idx ON loans (due_date);

-- щоб агент сам оновлював статуси
GRANT UPDATE ON loans TO ai_ro;
