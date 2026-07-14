namespace Discovery.Llm;

/// <summary>Why the model stopped generating. Callers must branch on this before trusting <see cref="ChatResponse.Text"/>.</summary>
public enum ChatStopReason
{
    /// <summary>Natural completion — the answer is whole.</summary>
    EndTurn,

    /// <summary>Hit the MaxTokens ceiling — the answer is TRUNCATED, not complete.</summary>
    MaxTokens,

    /// <summary>The model declined to answer. Content may be empty or partial.</summary>
    Refusal,

    /// <summary>A stop reason this abstraction doesn't model yet (e.g. tool use, until M5).</summary>
    Other,
}

/// <summary>Token counts for one model call — the raw material for cost instrumentation.</summary>
public sealed record TokenUsage(long InputTokens, long OutputTokens);

public sealed record ChatResponse
{
    public required string Text { get; init; }
    public required ChatStopReason StopReason { get; init; }
    public required TokenUsage Usage { get; init; }

    /// <summary>The concrete model that served the call (e.g. "claude-opus-4-8") — recorded for the audit log.</summary>
    public required string Model { get; init; }
}
