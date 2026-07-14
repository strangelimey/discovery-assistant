namespace Discovery.Llm;

/// <summary>
/// One turn in a conversation. Only user and assistant — the system prompt is
/// deliberately NOT a message role; it travels separately on <see cref="ChatRequest"/>.
/// </summary>
public enum ChatRole
{
    User,
    Assistant,
}

public sealed record ChatMessage(ChatRole Role, string Content)
{
    public static ChatMessage User(string content) => new(ChatRole.User, content);
    public static ChatMessage Assistant(string content) => new(ChatRole.Assistant, content);
}
