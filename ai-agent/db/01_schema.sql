-- Бібліотека: та сама предметна область, що й у SQL Server-частині репозиторію,
-- перенесена на PostgreSQL і скорочена до того, що потрібно для демо з ШІ.
-- COMMENT ON — це документація, яку читають і люди, і модель (див. SchemaContext.cs).

CREATE TABLE categories (
    id        int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    name      text NOT NULL UNIQUE,
    parent_id int REFERENCES categories (id)
);

CREATE TABLE authors (
    id          int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    first_name  text NOT NULL,
    last_name   text NOT NULL,
    nationality text
);

CREATE TABLE books (
    id               int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    isbn             text NOT NULL UNIQUE,
    title            text NOT NULL,
    category_id      int  NOT NULL REFERENCES categories (id),
    published_year   int,
    page_count       int CHECK (page_count > 0),
    language         text NOT NULL DEFAULT 'uk',
    total_copies     int  NOT NULL DEFAULT 1 CHECK (total_copies >= 0),
    available_copies int  NOT NULL DEFAULT 1,
    CHECK (available_copies BETWEEN 0 AND total_copies)
);

CREATE TABLE book_authors (
    book_id   int NOT NULL REFERENCES books (id) ON DELETE CASCADE,
    author_id int NOT NULL REFERENCES authors (id) ON DELETE CASCADE,
    PRIMARY KEY (book_id, author_id)
);

CREATE TABLE members (
    id                int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    card_number       text NOT NULL UNIQUE,
    first_name        text NOT NULL,
    last_name         text NOT NULL,
    email             text NOT NULL UNIQUE,
    member_since      date NOT NULL,
    is_active         boolean NOT NULL DEFAULT true,
    max_books_allowed int NOT NULL DEFAULT 5 CHECK (max_books_allowed > 0)
);

CREATE TABLE loans (
    id            int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    member_id     int  NOT NULL REFERENCES members (id),
    book_id       int  NOT NULL REFERENCES books (id),
    borrowed_at   date NOT NULL,
    due_date      date NOT NULL,
    returned_at   date,
    status        smallint NOT NULL DEFAULT 0 CHECK (status BETWEEN 0 AND 3),
    renewal_count int  NOT NULL DEFAULT 0 CHECK (renewal_count BETWEEN 0 AND 2),
    CHECK (due_date > borrowed_at),
    CHECK (returned_at IS NULL OR returned_at >= borrowed_at)
);

CREATE INDEX loans_member_idx ON loans (member_id);
CREATE INDEX loans_book_idx   ON loans (book_id);

COMMENT ON TABLE  members IS 'Читачі бібліотеки';
COMMENT ON COLUMN members.card_number IS 'Номер читацького квитка, формат L-0001; так читач називає себе';
COMMENT ON TABLE  loans IS 'Видачі книг: один рядок = один примірник, виданий одному читачу';
COMMENT ON COLUMN loans.status IS '0 = на руках, 1 = повернено, 2 = прострочено (не повернено після due_date), 3 = втрачено';
COMMENT ON COLUMN loans.due_date IS 'Останній день, коли книгу можна повернути без штрафу';
COMMENT ON COLUMN loans.returned_at IS 'NULL = книга ще не повернена';
COMMENT ON COLUMN books.available_copies IS 'Скільки примірників зараз на полиці (не видані)';
COMMENT ON COLUMN books.language IS 'Код мови ISO 639-1: uk, en, pl…';
