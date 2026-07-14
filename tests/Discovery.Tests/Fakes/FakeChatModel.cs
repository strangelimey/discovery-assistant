using Discovery.Llm;

namespace Discovery.Tests.Fakes;

/// <summary>
/// A scriptable IChatModel: tests configure what each call returns (or
/// throws) and inspect every request that was made. This is the payoff of
/// the port - the entire application can be exercised without a network.
/// </summary>
public sealed class FakeChatModel : IChatModel
{
	public List<ChatRequest> Requests { get; } = [];

	public Func<ChatRequest, ChatResponse> OnComplete { get; set; } =
		_ => Canned("fake answer");

	public Func<ChatRequest, IReadOnlyList<ChatStreamEvent>> OnStream { get; set; } =
		_ => [new ChatStreamEvent.TextDelta("fake"), new ChatStreamEvent.Completed(Canned("fake"))];

	/// <summary>Return a StructuredResponse&lt;T&gt; (boxed) or throw. Dequeued per call when scripted as a queue.</summary>
	public Queue<Func<ChatRequest, object>> OnStructured { get; } = new();

	public Task<ChatResponse> CompleteAsync(ChatRequest request, CancellationToken cancellationToken = default)
	{
		Requests.Add(request);
		return Task.FromResult(OnComplete(request));
	}

	public async IAsyncEnumerable<ChatStreamEvent> StreamAsync(
		ChatRequest request,
		[System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		Requests.Add(request);
		foreach (var streamEvent in OnStream(request))
		{
			await Task.Yield();
			yield return streamEvent;
		}
	}

	public Task<StructuredResponse<T>> CompleteStructuredAsync<T>(
		ChatRequest request,
		CancellationToken cancellationToken = default)
	{
		Requests.Add(request);
		var produce = OnStructured.Dequeue();
		return Task.FromResult((StructuredResponse<T>)produce(request));
	}

	public static ChatResponse Canned(
		string text,
		ChatStopReason stopReason = ChatStopReason.EndTurn,
		long inputTokens = 100,
		long outputTokens = 50) => new()
	{
		Text = text,
		StopReason = stopReason,
		Usage = new TokenUsage(inputTokens, outputTokens),
		Model = "fake-model",
	};
}
