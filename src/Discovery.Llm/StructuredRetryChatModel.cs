namespace Discovery.Llm;

/// <summary>
/// Decorator adding the typed-retry policy for structured output: when an
/// attempt completes normally but fails validation, the model's own output
/// and the concrete validation error are appended to the conversation and
/// the request is retried. Refusals and truncations are NOT retried -
/// re-sending an identical request cannot fix either.
/// Plain and streaming calls pass through untouched.
/// </summary>
public sealed class StructuredRetryChatModel(IChatModel inner, int maxAttempts = 2) : IChatModel
{
	public Task<ChatResponse> CompleteAsync(ChatRequest request, CancellationToken cancellationToken = default) =>
		inner.CompleteAsync(request, cancellationToken);

	public IAsyncEnumerable<ChatStreamEvent> StreamAsync(ChatRequest request, CancellationToken cancellationToken = default) =>
		inner.StreamAsync(request, cancellationToken);

	public async Task<StructuredResponse<T>> CompleteStructuredAsync<T>(
		ChatRequest request,
		CancellationToken cancellationToken = default)
	{
		var currentRequest = request;

		for (var attempt = 1; ; attempt++)
		{
			try
			{
				return await inner.CompleteStructuredAsync<T>(currentRequest, cancellationToken);
			}
			catch (StructuredOutputException ex)
				when (ex.Response.StopReason == ChatStopReason.EndTurn && attempt < maxAttempts)
			{
				currentRequest = request with
				{
					Messages =
					[
						.. request.Messages,
						ChatMessage.Assistant(ex.Response.Text),
						ChatMessage.User(
							$"That response failed validation: {ex.Message}. " +
							"Respond again with ONLY a JSON object matching the schema."),
					],
				};
			}
		}
	}
}
