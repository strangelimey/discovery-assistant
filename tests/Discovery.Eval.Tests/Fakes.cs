using Discovery.Core;
using Discovery.Llm;

namespace Discovery.Eval.Tests;

/// <summary>Scriptable IChatModel for judge tests: structured responses only, captures requests.</summary>
public sealed class FakeJudgeModel : IChatModel
{
	public List<ChatRequest> Requests { get; } = [];
	public Queue<object> StructuredResults { get; } = new();

	public Task<ChatResponse> CompleteAsync(ChatRequest request, CancellationToken cancellationToken = default) =>
		throw new NotSupportedException("judge uses structured output only");

	public IAsyncEnumerable<ChatStreamEvent> StreamAsync(ChatRequest request, CancellationToken cancellationToken = default) =>
		throw new NotSupportedException("judge uses structured output only");

	public Task<StructuredResponse<T>> CompleteStructuredAsync<T>(
		ChatRequest request, CancellationToken cancellationToken = default)
	{
		Requests.Add(request);
		return Task.FromResult((StructuredResponse<T>)StructuredResults.Dequeue());
	}

	public static ChatResponse Envelope() => new()
	{
		Text = "{}",
		StopReason = ChatStopReason.EndTurn,
		Usage = new TokenUsage(100, 20),
		Model = "fake-judge",
	};
}

/// <summary>Maps question text to a scripted MatterAnswer.</summary>
public sealed class FakeAnswerer(Func<string, MatterAnswer> answerFor) : IQuestionAnswerer
{
	public Task<MatterAnswer> AnswerAsync(
		Guid matterId, string question, CancellationToken cancellationToken = default) =>
		Task.FromResult(answerFor(question));
}

public static class TestData
{
	public static ScoredChunk Chunk(string text, string sourceRef = "doc.txt", double similarity = 0.7) => new(
		new Chunk
		{
			Id = Guid.NewGuid(),
			DocumentId = Guid.NewGuid(),
			Index = 0,
			StartOffset = 0,
			Text = text,
		},
		sourceRef,
		similarity);

	public static MatterAnswer Answered(string text, params ScoredChunk[] retrieved) => new()
	{
		Answered = true,
		Text = text,
		Citations = [new AnswerCitation(Guid.NewGuid(), "doc.txt")],
		Retrieved = retrieved,
	};

	public static MatterAnswer Refused(string text = "The passages do not contain this.") => new()
	{
		Answered = false,
		Text = text,
		Citations = [],
		Retrieved = [],
	};
}
