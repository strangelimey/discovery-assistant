using Anthropic;
using Discovery.Llm;

namespace Discovery.Tests;

/// <summary>
/// Runs the attributed test only when ANTHROPIC_API_KEY is set; otherwise the
/// test reports as skipped. Keeps CI green without secrets while letting a
/// developer smoke-test the live integration locally.
/// </summary>
public sealed class AnthropicApiFactAttribute : FactAttribute
{
	public AnthropicApiFactAttribute()
	{
		if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")))
		{
			Skip = "ANTHROPIC_API_KEY is not set - skipping live API smoke test.";
		}
	}
}

public class AnthropicChatModelSmokeTests
{
	[AnthropicApiFact]
	public async Task Completes_a_trivial_request_against_the_live_api()
	{
		IChatModel chatModel = new AnthropicChatModel(new AnthropicClient(), "claude-opus-4-8");

		var response = await chatModel.CompleteAsync(new ChatRequest
		{
			SystemPrompt = "You are a terse assistant. Answer in one word.",
			Messages = [ChatMessage.User("What is the capital of France?")],
			MaxTokens = 512,
		});

		Assert.Equal(ChatStopReason.EndTurn, response.StopReason);
		Assert.Contains("Paris", response.Text);
		Assert.True(response.Usage.InputTokens > 0);
		Assert.True(response.Usage.OutputTokens > 0);
	}

	[AnthropicApiFact]
	public async Task Streams_text_deltas_then_a_completed_envelope()
	{
		IChatModel chatModel = new AnthropicChatModel(new AnthropicClient(), "claude-opus-4-8");

		var deltas = new List<string>();
		ChatStreamEvent.Completed? completed = null;

		await foreach (var streamEvent in chatModel.StreamAsync(new ChatRequest
		{
			Messages = [ChatMessage.User("Count from 1 to 20, comma separated. Nothing else.")],
			MaxTokens = 1024,
		}))
		{
			switch (streamEvent)
			{
				case ChatStreamEvent.TextDelta delta:
					Assert.Null(completed); // no text after the envelope
					deltas.Add(delta.Text);
					break;
				case ChatStreamEvent.Completed done:
					completed = done;
					break;
			}
		}

		Assert.NotNull(completed);
		Assert.True(deltas.Count > 1, $"expected several deltas, got {deltas.Count}");
		Assert.Equal(string.Concat(deltas), completed.Response.Text);
		Assert.Contains("20", completed.Response.Text);
		Assert.Equal(ChatStopReason.EndTurn, completed.Response.StopReason);
		Assert.True(completed.Response.Usage.InputTokens > 0);
		Assert.True(completed.Response.Usage.OutputTokens > 0);
	}

	private sealed record ExtractedParticipant(string FullName, string Organisation, bool IsLegalCounsel);

	[AnthropicApiFact]
	public async Task Extracts_a_typed_object_via_structured_output()
	{
		// Composed as in production: retry policy around the provider adapter.
		IChatModel chatModel = new StructuredRetryChatModel(
			new AnthropicChatModel(new AnthropicClient(), "claude-opus-4-8"));

		var result = await chatModel.CompleteStructuredAsync<ExtractedParticipant>(new ChatRequest
		{
			SystemPrompt = "Extract the participant described in the user's text.",
			Messages =
			[
				ChatMessage.User(
					"Deposition attended by Sarah Whitfield of Harrington & Bligh LLP, " +
					"acting as counsel for the defendant."),
			],
			MaxTokens = 2048,
		});

		Assert.Equal("Sarah Whitfield", result.Value.FullName);
		Assert.Contains("Harrington", result.Value.Organisation);
		Assert.True(result.Value.IsLegalCounsel);
		Assert.Equal(ChatStopReason.EndTurn, result.Envelope.StopReason);
	}
}
