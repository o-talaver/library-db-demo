-- Документи (правила бібліотеки) для пошуку за змістом.
-- Текст і його ембединг живуть в одному рядку: видалили документ — зник і вектор.

CREATE EXTENSION IF NOT EXISTS vector;

CREATE TABLE doc_chunks (
    id        int GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    source    text NOT NULL,             -- файл у corpus/
    heading   text NOT NULL,             -- заголовок розділу
    body      text NOT NULL,
    embedding vector(1536) NOT NULL,     -- text-embedding-3-small
    UNIQUE (source, heading)
);

-- ANN-індекс для косинусної відстані (оператор <=>).
CREATE INDEX doc_chunks_embedding_idx ON doc_chunks USING hnsw (embedding vector_cosine_ops);

COMMENT ON TABLE doc_chunks IS 'Фрагменти правил бібліотеки з ембедингами; шукати через інструмент search_docs, не SQL';
