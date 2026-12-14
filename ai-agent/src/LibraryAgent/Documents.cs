using Npgsql;
using OpenAI.Embeddings;
using Pgvector;

record DocHit(string Source, string Heading, string Body, double Distance);

/// <summary>
/// Документи в базі: markdown → фрагменти за заголовками → ембединги → таблиця doc_chunks.
/// </summary>
static class Documents
{
    // Один фрагмент = один розділ «## …». Розумна нарізка важливіша за модель.
    public static IEnumerable<(string Source, string Heading, string Body)> Chunk(string path)
    {
        var source = Path.GetFileName(path);
        string? heading = null;
        var body = new List<string>();
        foreach (var line in File.ReadLines(path).Append("## "))
        {
            if (!line.StartsWith("## ")) { if (heading != null) body.Add(line); continue; }
            if (heading != null) yield return (source, heading, string.Join('\n', body).Trim());
            heading = line[3..].Trim();
            body.Clear();
        }
    }

    public static async Task IngestAsync(NpgsqlDataSource adminDb, EmbeddingClient embeddings, string corpusDir)
    {
        var chunks = Directory.GetFiles(corpusDir, "*.md").Order().SelectMany(Chunk).ToList();

        // Один запит до моделі ембедингів на всі фрагменти.
        var vectors = (await embeddings.GenerateEmbeddingsAsync(
            chunks.Select(c => $"{c.Heading}\n{c.Body}"))).Value;

        for (var i = 0; i < chunks.Count; i++)
        {
            var (source, heading, body) = chunks[i];
            var vector = vectors[i].ToFloats();
            // Ідемпотентно: повторний запуск оновлює, а не дублює.
            await using var cmd = adminDb.CreateCommand("""
                INSERT INTO doc_chunks (source, heading, body, embedding)
                VALUES ($1, $2, $3, $4)
                ON CONFLICT (source, heading) DO UPDATE SET body = EXCLUDED.body, embedding = EXCLUDED.embedding
                """);
            cmd.Parameters.Add(new() { Value = source });
            cmd.Parameters.Add(new() { Value = heading });
            cmd.Parameters.Add(new() { Value = body });
            cmd.Parameters.Add(new() { Value = new Vector(vector) });
            await cmd.ExecuteNonQueryAsync();

            var head = string.Join(", ", vector.Span[..4].ToArray().Select(x => x.ToString("F4")));
            Console.WriteLine($"{source} › {heading,-32} → [{head}, …] ({vector.Length} чисел)");
        }
    }

    public static async Task<List<DocHit>> SearchAsync(
        NpgsqlDataSource db, EmbeddingClient embeddings, string query, int limit)
    {
        var q = (await embeddings.GenerateEmbeddingAsync(query)).Value.ToFloats();

        await using var cmd = db.CreateCommand("""
            SELECT source, heading, body, embedding <=> $1 AS distance
            FROM doc_chunks
            ORDER BY embedding <=> $1
            LIMIT $2
            """);
        cmd.Parameters.Add(new() { Value = new Vector(q) });
        cmd.Parameters.Add(new() { Value = limit });

        var hits = new List<DocHit>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            hits.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetDouble(3)));
        return hits;
    }
}
