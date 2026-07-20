using Discovery.Guardrails;
using Discovery.Llm;
using Discovery.Tests.Fakes;

namespace Discovery.Tests;

public class RedactingModelDecoratorTests
{
	private static readonly PiiRedactor Redactor = new();

	[Fact]
	public async Task Chat_requests_are_redacted_before_reaching_the_inner_model()
	{
		var fake = new FakeChatModel();
		var model = new RedactingChatModel(fake, Redactor);

		await model.CompleteAsync(new ChatRequest
		{
			SystemPrompt = "Client SSN is 457-55-5462.",
			Messages = [ChatMessage.User("Card 4111 1111 1111 1111 was used.")],
			MaxTokens = 128,
		});

		var seen = Assert.Single(fake.Requests);
		Assert.Equal("Client SSN is [REDACTED:SSN].", seen.SystemPrompt);
		Assert.Equal("Card [REDACTED:CARD] was used.", Assert.Single(seen.Messages).Content);
	}

	[Fact]
	public async Task Structured_and_streamed_paths_are_covered_too()
	{
		var fake = new FakeChatModel();
		fake.OnStructured.Enqueue(_ => new StructuredResponse<string>("ok", FakeChatModel.Canned("{}")));
		var model = new RedactingChatModel(fake, Redactor);

		await model.CompleteStructuredAsync<string>(new ChatRequest
		{
			Messages = [ChatMessage.User("SSN 457-55-5462")],
			MaxTokens = 128,
		});

		await foreach (var _ in model.StreamAsync(new ChatRequest
		{
			Messages = [ChatMessage.User("SSN 521-04-8813")],
			MaxTokens = 128,
		}))
		{
		}

		Assert.Equal(2, fake.Requests.Count);
		Assert.All(fake.Requests, r => Assert.DoesNotContain("457-55", r.Messages[0].Content + r.Messages[0].Content));
		Assert.Contains("[REDACTED:SSN]", fake.Requests[0].Messages[0].Content);
		Assert.Contains("[REDACTED:SSN]", fake.Requests[1].Messages[0].Content);
	}

	[Fact]
	public async Task Embedding_inputs_are_redacted_before_reaching_the_inner_model()
	{
		var fake = new FakeEmbeddingModel();
		var model = new RedactingEmbeddingModel(fake, Redactor);

		await model.EmbedAsync(["Chunk mentioning SSN 457-55-5462.", "Clean chunk."]);

		var batch = Assert.Single(fake.Batches);
		Assert.Equal("Chunk mentioning SSN [REDACTED:SSN].", batch[0]);
		Assert.Equal("Clean chunk.", batch[1]);
	}
}
