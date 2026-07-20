using Discovery.Llm;

namespace Discovery.Guardrails;

/// <summary>
/// Applies PII redaction to everything outbound on the chat port: system
/// prompt and every message, on every path (complete, stream, structured).
/// Sits INNERMOST in the chat stack - retry-appended echoes pass through it
/// too, so nothing reaches the provider adapter unredacted.
/// </summary>
public sealed class RedactingChatModel(IChatModel inner, PiiRedactor redactor) : IChatModel
{
	public Task<ChatResponse> CompleteAsync(ChatRequest request, CancellationToken cancellationToken = default) =>
		inner.CompleteAsync(Redact(request), cancellationToken);

	public IAsyncEnumerable<ChatStreamEvent> StreamAsync(ChatRequest request, CancellationToken cancellationToken = default) =>
		inner.StreamAsync(Redact(request), cancellationToken);

	public Task<StructuredResponse<T>> CompleteStructuredAsync<T>(ChatRequest request, CancellationToken cancellationToken = default) =>
		inner.CompleteStructuredAsync<T>(Redact(request), cancellationToken);

	private ChatRequest Redact(ChatRequest request) => request with
	{
		SystemPrompt = request.SystemPrompt is { } systemPrompt ? redactor.Redact(systemPrompt) : null,
		Messages = request.Messages
			.Select(m => m with { Content = redactor.Redact(m.Content) })
			.ToList(),
	};
}

/// <summary>Applies PII redaction to every text sent for embedding (ingestion and questions alike).</summary>
public sealed class RedactingEmbeddingModel(IEmbeddingModel inner, PiiRedactor redactor) : IEmbeddingModel
{
	public int Dimensions => inner.Dimensions;

	public Task<EmbeddingResult> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken = default) =>
		inner.EmbedAsync(inputs.Select(redactor.Redact).ToArray(), cancellationToken);
}
