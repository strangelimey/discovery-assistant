namespace Discovery.Llm;

/// <summary>
/// The port through which the entire application talks to a chat LLM.
/// One instance is bound to one configured provider+model; swapping vendors
/// (Anthropic ↔ OpenAI) or tiers (frontier ↔ cheap) is a composition-root
/// decision, invisible to callers. Nothing outside Discovery.Llm may
/// reference a provider SDK type.
/// </summary>
public interface IChatModel
{
	/// <summary>One request, one complete answer. Use for background/batch work.</summary>
	Task<ChatResponse> CompleteAsync(ChatRequest request, CancellationToken cancellationToken = default);

	/// <summary>
	/// The same request, but answer text is yielded as it is generated —
	/// for interactive UIs. Ends with a <see cref="ChatStreamEvent.Completed"/>
	/// carrying the full response envelope.
	/// </summary>
	IAsyncEnumerable<ChatStreamEvent> StreamAsync(ChatRequest request, CancellationToken cancellationToken = default);

	/// <summary>
	/// One request whose answer must be an instance of <typeparamref name="T"/>.
	/// The provider is constrained to a JSON schema derived from T, the reply
	/// is validated by deserialization, and one corrective retry is attempted
	/// on invalid output before a <see cref="StructuredOutputException"/> is thrown.
	/// </summary>
	Task<StructuredResponse<T>> CompleteStructuredAsync<T>(ChatRequest request, CancellationToken cancellationToken = default);
}
