using System.Text;
using System.Text.Json;
using Npgsql;
using OpenAI.Chat;
using OpenAI.Embeddings;

/// <summary>
/// Інструменти агента. Модель бачить лише назву, опис і JSON-схему аргументів;
/// виконує їх наш код — і саме тут вирішується, що агенту дозволено.
/// </summary>
class Tools(NpgsqlDataSource agentDb, EmbeddingClient embeddings)
{
    const int MaxRows = 30;

    public static readonly ChatTool RunSql = ChatTool.CreateFunctionTool(
        functionName: "run_sql",
        functionDescription: "Виконує один SQL-запит SELECT у базі бібліотеки (PostgreSQL 18) і повертає рядки.",
        functionParameters: BinaryData.FromString("""
            {
              "type": "object",
              "properties": { "sql": { "type": "string", "description": "Один запит SELECT" } },
              "required": ["sql"],
              "additionalProperties": false
            }
            """));

    public static readonly ChatTool SearchDocs = ChatTool.CreateFunctionTool(
        functionName: "search_docs",
        functionDescription: "Шукає в правилах бібліотеки за змістом питання: терміни, продовження, штрафи і їхні ліміти, " +
                             "втрата книг, бронювання, послуги. Тарифів і правил у базі немає — лише тут.",
        functionParameters: BinaryData.FromString("""
            {
              "type": "object",
              "properties": { "query": { "type": "string", "description": "Що шукати, своїми словами" } },
              "required": ["query"],
              "additionalProperties": false
            }
            """));

    public async Task<string> ExecuteAsync(ChatToolCall call)
    {
        using var args = JsonDocument.Parse(call.FunctionArguments);
        return call.FunctionName switch
        {
            "run_sql" => await RunSqlAsync(args.RootElement.GetProperty("sql").GetString()!),
            "search_docs" => await SearchDocsAsync(args.RootElement.GetProperty("query").GetString()!),
            _ => $"ERROR: невідомий інструмент {call.FunctionName}"
        };
    }

    // Жодних перевірок «чи починається з SELECT»: захист — це роль ai_ro у базі (db/04_ai_ro.sql).
    // Помилку повертаємо моделі як текст: вона прочитає її і виправить запит сама.
    public async Task<string> RunSqlAsync(string sql)
    {
        try
        {
            await using var cmd = agentDb.CreateCommand(sql);
            await using var r = await cmd.ExecuteReaderAsync();
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(" | ", Enumerable.Range(0, r.FieldCount).Select(r.GetName)));
            var rows = 0;
            while (await r.ReadAsync())
            {
                if (++rows > MaxRows) { sb.AppendLine($"… (показано перші {MaxRows} рядків)"); break; }
                sb.AppendLine(string.Join(" | ", Enumerable.Range(0, r.FieldCount)
                    .Select(i => r.GetValue(i) switch
                    {
                        DBNull => "NULL",
                        DateTime d => d.ToString("yyyy-MM-dd"),
                        var v => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture)
                    })));
            }
            if (rows == 0) sb.AppendLine("(0 рядків)");
            return sb.ToString();
        }
        catch (PostgresException e)
        {
            return $"ERROR: {e.MessageText}";
        }
    }

    // Пошук за змістом: питання → вектор → найближчі фрагменти за косинусною відстанню.
    public async Task<string> SearchDocsAsync(string query)
    {
        var sb = new StringBuilder();
        foreach (var hit in await Documents.SearchAsync(agentDb, embeddings, query, limit: 3))
            sb.AppendLine($"[{hit.Source} › {hit.Heading}] (відстань {hit.Distance:F3})\n{hit.Body}\n");
        return sb.Length > 0 ? sb.ToString() : "(нічого не знайдено: таблиця doc_chunks порожня, спершу запустіть ingest)";
    }
}
