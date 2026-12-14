using OpenAI.Chat;

/// <summary>
/// Агентний цикл: модель → (виклик інструмента → результат у контекст)* → відповідь.
/// Уся «агентність» — це цей while і список повідомлень, що росте.
/// </summary>
class Agent(ChatClient chat, Tools tools, string systemPrompt)
{
    const int MaxSteps = 10;
    readonly List<ChatMessage> messages = [new SystemChatMessage(systemPrompt)];

    public async Task<string> AskAsync(string question)
    {
        messages.Add(new UserChatMessage(question));
        var options = new ChatCompletionOptions { Tools = { Tools.RunSql, Tools.SearchDocs } };

        for (var step = 1; step <= MaxSteps; step++)
        {
            // Щоразу відправляємо ВСЮ історію: модель не має пам'яті між запитами.
            ChatCompletion reply = await chat.CompleteChatAsync(messages, options);
            Trace.Step(step, messages.Count, reply.Usage);

            if (reply.FinishReason != ChatFinishReason.ToolCalls)
            {
                var answer = reply.Content.Count > 0 ? reply.Content[0].Text : "";
                messages.Add(new AssistantChatMessage(reply));
                return answer;
            }

            // Модель не виконує SQL — вона просить нас це зробити.
            messages.Add(new AssistantChatMessage(reply));
            foreach (var call in reply.ToolCalls)
            {
                Trace.ToolCall(call);
                var result = await tools.ExecuteAsync(call);
                Trace.ToolResult(result);
                messages.Add(new ToolChatMessage(call.Id, result));
            }
        }
        return "Зупинено: забагато кроків.";
    }
}
