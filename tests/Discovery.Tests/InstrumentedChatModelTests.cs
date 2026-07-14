using Discovery.Llm;
using Discovery.Tests.Fakes;

namespace Discovery.Tests;

public class InstrumentedChatModelTests
{
	private static readonly ModelPricing Pricing = new(5m, 25m);

	private static ChatRequest Request() => new()
	{
		Messages = [ChatMessage.User("hello")],
		MaxTokens = 256,
	};

	[Fact]
	public async Task Logs_tokens_and_cost_for_a_completion()
	{
		var fake = new FakeChatModel
		{
			OnComplete = _ => FakeChatModel.Canned("hi", inputTokens: 100, outputTokens: 50),
		};
		var logger = new ListLogger<InstrumentedChatModel>();
		var model = new InstrumentedChatModel(fake, Pricing, logger);

		var response = await model.CompleteAsync(Request());

		Assert.Equal("hi", response.Text);
		var line = Assert.Single(logger.Lines);
		Assert.Contains("inputTokens=100", line);
		Assert.Contains("outputTokens=50", line);
		Assert.Contains("costUsd=0.00175", line);
	}

	[Fact]
	public async Task Streams_pass_through_unchanged_and_are_logged_once_complete()
	{
		var envelope = FakeChatModel.Canned("ab", inputTokens: 10, outputTokens: 2);
		var fake = new FakeChatModel
		{
			OnStream = _ =>
			[
				new ChatStreamEvent.TextDelta("a"),
				new ChatStreamEvent.TextDelta("b"),
				new ChatStreamEvent.Completed(envelope),
			],
		};
		var logger = new ListLogger<InstrumentedChatModel>();
		var model = new InstrumentedChatModel(fake, Pricing, logger);

		var events = new List<ChatStreamEvent>();
		await foreach (var streamEvent in model.StreamAsync(Request()))
		{
			events.Add(streamEvent);
		}

		Assert.Equal(3, events.Count);
		Assert.Equal(envelope, Assert.IsType<ChatStreamEvent.Completed>(events[2]).Response);
		var line = Assert.Single(logger.Lines);
		Assert.Contains("LLM stream", line);
		Assert.Contains("firstTokenMs=", line);
	}

	[Fact]
	public async Task Failed_structured_attempts_are_still_costed()
	{
		var fake = new FakeChatModel();
		fake.OnStructured.Enqueue(_ => throw new StructuredOutputException(
			"invalid",
			FakeChatModel.Canned("not json", inputTokens: 200, outputTokens: 80)));

		var logger = new ListLogger<InstrumentedChatModel>();
		var model = new InstrumentedChatModel(fake, Pricing, logger);

		await Assert.ThrowsAsync<StructuredOutputException>(
			() => model.CompleteStructuredAsync<object>(Request()));

		var line = Assert.Single(logger.Lines);
		Assert.Contains("structured:invalid", line);
		Assert.Contains("inputTokens=200", line);
		Assert.Contains("outputTokens=80", line);
	}
}
