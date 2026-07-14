using Discovery.Llm;
using Discovery.Tests.Fakes;

namespace Discovery.Tests;

public class StructuredRetryChatModelTests
{
	private sealed record Extracted(string Name);

	private static ChatRequest Request() => new()
	{
		Messages = [ChatMessage.User("extract the name")],
		MaxTokens = 256,
	};

	[Fact]
	public async Task Retries_invalid_output_with_the_error_fed_back()
	{
		var fake = new FakeChatModel();
		fake.OnStructured.Enqueue(_ => throw new StructuredOutputException(
			"missing required property 'name'",
			FakeChatModel.Canned("{\"nam\": \"Sarah\"}")));
		fake.OnStructured.Enqueue(_ => new StructuredResponse<Extracted>(
			new Extracted("Sarah"), FakeChatModel.Canned("{\"name\": \"Sarah\"}")));

		var model = new StructuredRetryChatModel(fake);
		var result = await model.CompleteStructuredAsync<Extracted>(Request());

		Assert.Equal("Sarah", result.Value.Name);
		Assert.Equal(2, fake.Requests.Count);

		// The corrective request must contain the original ask, the model's
		// bad output as an assistant turn, and the validation error.
		var retry = fake.Requests[1];
		Assert.Equal(3, retry.Messages.Count);
		Assert.Equal(ChatRole.Assistant, retry.Messages[1].Role);
		Assert.Contains("nam", retry.Messages[1].Content);
		Assert.Equal(ChatRole.User, retry.Messages[2].Role);
		Assert.Contains("missing required property 'name'", retry.Messages[2].Content);
	}

	[Fact]
	public async Task Does_not_retry_refusals()
	{
		var fake = new FakeChatModel();
		fake.OnStructured.Enqueue(_ => throw new StructuredOutputException(
			"Model stopped with Refusal instead of completing structured output.",
			FakeChatModel.Canned("", ChatStopReason.Refusal)));

		var model = new StructuredRetryChatModel(fake);

		var ex = await Assert.ThrowsAsync<StructuredOutputException>(
			() => model.CompleteStructuredAsync<Extracted>(Request()));

		Assert.Equal(ChatStopReason.Refusal, ex.Response.StopReason);
		Assert.Single(fake.Requests);
	}

	[Fact]
	public async Task Gives_up_after_max_attempts()
	{
		var fake = new FakeChatModel();
		fake.OnStructured.Enqueue(_ => throw new StructuredOutputException(
			"invalid", FakeChatModel.Canned("not json")));
		fake.OnStructured.Enqueue(_ => throw new StructuredOutputException(
			"still invalid", FakeChatModel.Canned("still not json")));

		var model = new StructuredRetryChatModel(fake, maxAttempts: 2);

		var ex = await Assert.ThrowsAsync<StructuredOutputException>(
			() => model.CompleteStructuredAsync<Extracted>(Request()));

		Assert.Equal("still invalid", ex.Message);
		Assert.Equal(2, fake.Requests.Count);
	}
}
