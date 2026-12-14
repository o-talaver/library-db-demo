using Npgsql;
using OpenAI.Chat;
using OpenAI.Embeddings;
using Pgvector.Npgsql;

// Налаштування: змінні середовища або файл ai-agent/.env (див. .env.example).
DotNetEnv.Env.TraversePath().NoClobber().Load();   // змінна середовища важливіша за .env
string Env(string name, string fallback) => Environment.GetEnvironmentVariable(name) ?? fallback;

var model = Env("OPENAI_MODEL", "gpt-5.5");
var apiKey = Env("OPENAI_API_KEY", "");

// Два підключення — дві ролі: postgres пише документи, ai_ro лише читає (його отримує агент).
NpgsqlDataSource Connect(string cs) { var b = new NpgsqlDataSourceBuilder(cs); b.UseVector(); return b.Build(); }
await using var adminDb = Connect(Env("LIBRARY_DB_ADMIN",
    "Host=localhost;Port=5434;Database=library;Username=postgres;Password=postgres"));
await using var agentDb = Connect(Env("LIBRARY_DB_AGENT",
    "Host=localhost;Port=5434;Database=library;Username=ai_ro;Password=ai_ro_demo;Application Name=ai-agent"));

var command = args.Length > 0 ? args[0] : "help";
var text = string.Join(' ', args.Skip(1));

if (command == "schema")
{
    Console.WriteLine(await SystemPromptAsync());
    return;
}
if (command is not ("ask" or "chat" or "ingest" or "search" or "mcp"))
{
    Console.WriteLine("""
        dotnet run -- schema            що модель знає про базу (системний промпт)
        dotnet run -- ask "питання"     одне питання, з усіма кроками агента
        dotnet run -- chat              діалог (історія зберігається між питаннями)
        dotnet run -- ingest            правила з corpus/*.md → ембединги → doc_chunks
        dotnet run -- search "текст"    пошук за змістом без LLM: лише вектори і <=>
        dotnet run -- mcp               ті самі інструменти як MCP-сервер (stdio) для Claude Code
        """);
    return;
}
if (apiKey == "") { Console.Error.WriteLine("Задайте OPENAI_API_KEY (у .env або змінною середовища)."); return; }

var embeddings = new EmbeddingClient("text-embedding-3-small", apiKey);

switch (command)
{
    case "ingest":
        await Documents.IngestAsync(adminDb, embeddings, FindUp("corpus"));
        break;

    case "mcp":
        await McpServer.RunAsync(new Tools(agentDb, embeddings), agentDb);
        break;

    case "search":
        foreach (var hit in await Documents.SearchAsync(agentDb, embeddings, text, limit: 5))
            Console.WriteLine($"{hit.Distance:F3}  {hit.Source} › {hit.Heading}");
        break;

    case "ask":
    case "chat":
        var agent = new Agent(new ChatClient(model, apiKey), new Tools(agentDb, embeddings), await SystemPromptAsync());
        Trace.Write(ConsoleColor.DarkGray, $"модель: {model}");
        if (command == "ask") { Trace.Answer(await agent.AskAsync(text)); break; }
        while (true)
        {
            Console.Write("\n> ");   // порожній рядок — вихід
            if (Console.ReadLine() is not { Length: > 0 } line) break;
            Trace.Answer(await agent.AskAsync(line));
        }
        break;
}

// Системний промпт = роль + правила + схема, зібрана з каталогу бази.
async Task<string> SystemPromptAsync() => $"""
    Ти асистент бібліотекаря. Відповідай українською, коротко.
    Інструменти: run_sql — запит SELECT до бази PostgreSQL 18 (роль лише для читання);
    search_docs — пошук у правилах бібліотеки.
    Дані про книги, читачів і видачі бери тільки з run_sql, правила — тільки з search_docs.
    Якщо для відповіді бракує даних — зроби ще запит сам, не перепитуй користувача.
    Нічого не вигадуй: якщо даних у базі немає, так і скажи. Наприкінці назви, на чому ґрунтується відповідь.
    Сьогодні {DateTime.Today:yyyy-MM-dd}.

    Схема бази:
    {await SchemaContext.BuildAsync(agentDb)}
    """;

static string FindUp(string name)
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir != null; dir = dir.Parent)
        if (Directory.Exists(Path.Combine(dir.FullName, name))) return Path.Combine(dir.FullName, name);
    throw new DirectoryNotFoundException(name);
}
