using System.Text.Json;
using OpenAI.Chat;

/// <summary>Друк кроків агента, щоб на парі було видно весь цикл.</summary>
static class Trace
{
    public static void Step(int step, int messageCount, ChatTokenUsage usage) =>
        Write(ConsoleColor.DarkGray,
            $"\n── крок {step}: модель отримала {messageCount} повідомлень " +
            $"({usage.InputTokenCount} ток. на вході, {usage.OutputTokenCount} на виході)");

    public static void ToolCall(ChatToolCall call)
    {
        using var args = JsonDocument.Parse(call.FunctionArguments);
        var text = call.FunctionName == "run_sql"
            ? args.RootElement.GetProperty("sql").GetString()
            : args.RootElement.GetProperty("query").GetString();
        Write(ConsoleColor.Yellow, $"→ {call.FunctionName}");
        Write(ConsoleColor.Cyan, Indent(text!));
    }

    public static void ToolResult(string result)
    {
        var lines = result.TrimEnd().Split('\n');
        var shown = string.Join('\n', lines.Take(8)) + (lines.Length > 8 ? $"\n… ще {lines.Length - 8} рядків" : "");
        Write(result.StartsWith("ERROR") ? ConsoleColor.Red : ConsoleColor.Gray, "← " + Indent(shown).TrimStart());
    }

    public static void Answer(string text) => Write(ConsoleColor.Green, $"\n{text}\n");

    public static void Write(ConsoleColor color, string text)
    {
        Console.ForegroundColor = color;
        Console.WriteLine(text);
        Console.ResetColor();
    }

    static string Indent(string text) => "   " + text.Trim().Replace("\n", "\n   ");
}
