using Anthropic;
using Anthropic.Models.Messages;

namespace Discovery.Llm;

// Deliberately NOT in a Discovery.Llm.Anthropic sub-namespace: a namespace
// segment named "Anthropic" would shadow the SDK's root namespace and make
// every reference to it ambiguous.
public sealed class AnthropicChatModel(AnthropicClient client, string model) : IChatModel
{
	public async Task<ChatResponse> CompleteAsync(ChatRequest request, CancellationToken cancellationToken = default)
	{
		var parameters = new MessageCreateParams
		{
			Model = model,
			MaxTokens = request.MaxTokens,
			System = request.SystemPrompt is { } systemPrompt
				? (MessageCreateParamsSystem)systemPrompt
				: null,
			// Adaptive thinking: the model decides per-request whether to reason
			// privately before answering. Omitting this runs with thinking off.
			Thinking = new ThinkingConfigAdaptive(),
			Messages = request.Messages
				.Select(m => new MessageParam
				{
					Role = m.Role == ChatRole.User ? Role.User : Role.Assistant,
					Content = m.Content,
				})
				.ToList(),
		};

		var message = await client.Messages.Create(parameters, cancellationToken: cancellationToken);

		// Content is a list of typed blocks (thinking, text, tool_use...).
		// For a plain completion we keep only the text blocks.
		var text = string.Concat(
			message.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));

		// The SDK's StopReason is an ApiEnum wrapper whose ToString() is NOT
		// the wire value ("end_turn"); it does support equality against the
		// wire strings, so map that way.
		var stopReason = message.StopReason;
		var mappedStopReason =
			stopReason == "end_turn" ? ChatStopReason.EndTurn :
			stopReason == "max_tokens" ? ChatStopReason.MaxTokens :
			stopReason == "refusal" ? ChatStopReason.Refusal :
			ChatStopReason.Other;

		return new ChatResponse
		{
			Text = text,
			StopReason = mappedStopReason,
			Usage = new TokenUsage(message.Usage.InputTokens, message.Usage.OutputTokens),
			Model = message.Model.ToString() ?? model,
		};
	}
}
