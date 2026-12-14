using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using Npgsql;

/// <summary>
/// Ті самі інструменти, але як MCP-сервер: тепер їх може викликати будь-який MCP-клієнт
/// (Claude Code, Copilot, Cursor). Цикл і модель — на боці клієнта; тут лише інструменти.
/// </summary>
static class McpServer
{
    public static async Task RunAsync(Tools tools, NpgsqlDataSource agentDb)
    {
        var builder = Host.CreateApplicationBuilder();
        // stdout — це канал протоколу, тому журнал іде в stderr.
        builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Services.AddSingleton(tools).AddSingleton(agentDb);
        builder.Services.AddMcpServer().WithStdioServerTransport().WithTools<LibraryMcpTools>();
        await builder.Build().RunAsync();
    }
}

[McpServerToolType]
class LibraryMcpTools(Tools tools, NpgsqlDataSource agentDb)
{
    [McpServerTool(Name = "get_schema"),
     Description("Схема бази бібліотеки: таблиці, колонки, коментарі, ключі. Викликай перед першим SQL.")]
    public Task<string> GetSchema() => SchemaContext.BuildAsync(agentDb);

    [McpServerTool(Name = "run_sql"),
     Description("Виконує один SQL-запит SELECT у базі бібліотеки (PostgreSQL 18, роль лише для читання).")]
    public Task<string> RunSql([Description("Один запит SELECT")] string sql) => tools.RunSqlAsync(sql);

    [McpServerTool(Name = "search_docs"),
     Description("Шукає в правилах бібліотеки за змістом: терміни, штрафи і їхні ліміти, втрата книг, бронювання.")]
    public Task<string> SearchDocs([Description("Що шукати, своїми словами")] string query) => tools.SearchDocsAsync(query);
}
