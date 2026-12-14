using System.Text;
using Npgsql;

/// <summary>
/// Модель не підключена до бази: вона знає про схему рівно те, що ми покладемо в промпт.
/// Тут ми читаємо каталог PostgreSQL і перетворюємо його на компактний текст.
/// </summary>
static class SchemaContext
{
    // Ці таблиці агент бачить лише через окремий інструмент (search_docs).
    static readonly HashSet<string> Hidden = ["doc_chunks"];

    public static async Task<string> BuildAsync(NpgsqlDataSource db)
    {
        var sb = new StringBuilder();
        string? currentTable = null;

        // 1. Колонки, типи, NOT NULL і COMMENT ON — з системного каталогу.
        await using (var cmd = db.CreateCommand("""
            SELECT c.relname,
                   obj_description(c.oid, 'pg_class')      AS table_comment,
                   a.attname,
                   format_type(a.atttypid, a.atttypmod)    AS type,
                   a.attnotnull,
                   col_description(c.oid, a.attnum)        AS column_comment
            FROM pg_class c
            JOIN pg_namespace n ON n.oid = c.relnamespace
            JOIN pg_attribute a ON a.attrelid = c.oid
            WHERE n.nspname = 'public' AND c.relkind = 'r'
              AND a.attnum > 0 AND NOT a.attisdropped
            ORDER BY c.relname, a.attnum
            """))
        await using (var r = await cmd.ExecuteReaderAsync())
        {
            while (await r.ReadAsync())
            {
                var table = r.GetString(0);
                if (Hidden.Contains(table)) continue;
                if (table != currentTable)
                {
                    currentTable = table;
                    sb.Append($"\nTABLE {table}");
                    if (!r.IsDBNull(1)) sb.Append($" -- {r.GetString(1)}");
                    sb.AppendLine();
                }
                sb.Append($"  {r.GetString(2)} {r.GetString(3)}{(r.GetBoolean(4) ? " NOT NULL" : "")}");
                if (!r.IsDBNull(5)) sb.Append($" -- {r.GetString(5)}");
                sb.AppendLine();
            }
        }

        // 2. Ключі, зв'язки й перевірки: без FK модель вгадує, як з'єднувати таблиці.
        sb.AppendLine("\nCONSTRAINTS");
        await using (var cmd = db.CreateCommand("""
            SELECT conrelid::regclass::text, pg_get_constraintdef(oid)
            FROM pg_constraint
            WHERE connamespace = 'public'::regnamespace AND contype IN ('p', 'u', 'f', 'c')
            ORDER BY 1, 2
            """))
        await using (var r = await cmd.ExecuteReaderAsync())
        {
            while (await r.ReadAsync())
                if (!Hidden.Contains(r.GetString(0)))
                    sb.AppendLine($"  {r.GetString(0)}: {r.GetString(1)}");
        }

        return sb.ToString();
    }
}
