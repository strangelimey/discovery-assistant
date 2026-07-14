namespace Discovery.Llm;

/// <summary>
/// One event in a streamed completion. A stream is a sequence of
/// <see cref="TextDelta"/>s followed by exactly one <see cref="Completed"/> —
/// the latter carries the same <see cref="ChatResponse"/> envelope a
/// non-streamed call returns, so usage/cost capture works identically on
/// both paths.
/// </summary>
public abstract record ChatStreamEvent
{
	private ChatStreamEvent() { }

	/// <summary>The next fragment of answer text, in order. Render/append as it arrives.</summary>
	public sealed record TextDelta(string Text) : ChatStreamEvent;

	/// <summary>The stream finished; the full response envelope (text, stop reason, usage).</summary>
	public sealed record Completed(ChatResponse Response) : ChatStreamEvent;
}
