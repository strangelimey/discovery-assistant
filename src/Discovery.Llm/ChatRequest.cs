namespace Discovery.Llm;

/// <summary>
/// A provider-neutral chat request. Note what is absent: no model id — an
/// <see cref="IChatModel"/> instance is already bound to one configured model,
/// so callers choose a capability (injected instance), never a vendor string.
/// </summary>
public sealed record ChatRequest
{
    /// <summary>Instructions that frame the whole conversation (persona, rules, context).</summary>
    public string? SystemPrompt { get; init; }

    /// <summary>The conversation so far, oldest first. Must end with a user turn.</summary>
    public required IReadOnlyList<ChatMessage> Messages { get; init; }

    /// <summary>Hard ceiling on generated tokens. A required, conscious choice — not defaulted.</summary>
    public required int MaxTokens { get; init; }
}
