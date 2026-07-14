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
}
