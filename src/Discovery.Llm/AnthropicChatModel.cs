using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Anthropic;
using Anthropic.Core;
using Anthropic.Models.Messages;

namespace Discovery.Llm;

// Deliberately NOT in a Discovery.Llm.Anthropic sub-namespace: a namespace
// segment named "Anthropic" would shadow the SDK's root namespace and make
// every reference to it ambiguous.
// useAdaptiveThinking: adaptive thinking is supported on Opus/Sonnet-tier
// models and improves hard-question quality; smaller models (Haiku 4.5)
// reject the parameter, so callers binding those must pass false.
public sealed class AnthropicChatModel(
	AnthropicClient client,
	string model,
	bool useAdaptiveThinking = true) : IChatModel
{
	public async Task<ChatResponse> CompleteAsync(ChatRequest request, CancellationToken cancellationToken = default)
	{
		var message = await client.Messages.Create(BuildParams(request), cancellationToken: cancellationToken);
		return MapResponse(message);
	}

	private ChatResponse MapResponse(Message message)
	{
		// Content is a list of typed blocks (thinking, text, tool_use...).
		// For a plain completion we keep only the text blocks.
		var text = string.Concat(
			message.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));

		return new ChatResponse
		{
			Text = text,
			StopReason = MapStopReason(message.StopReason),
			Usage = new TokenUsage(message.Usage.InputTokens, message.Usage.OutputTokens),
			Model = message.Model.ToString() ?? model,
		};
	}

	public async IAsyncEnumerable<ChatStreamEvent> StreamAsync(
		ChatRequest request,
		[EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		var text = new StringBuilder();
		long inputTokens = 0;
		long outputTokens = 0;
		var servedByModel = model;
		var stopReason = ChatStopReason.Other;

		await foreach (var streamEvent in client.Messages.CreateStreaming(
			BuildParams(request), cancellationToken: cancellationToken))
		{
			// message_start carries the request-side metadata: which model is
			// serving us and how many input tokens the prompt cost.
			if (streamEvent.TryPickStart(out var start))
			{
				inputTokens = start.Message.Usage.InputTokens;
				servedByModel = start.Message.Model.ToString() ?? model;
			}
			// content_block_delta carries the actual generated fragments.
			// We forward text; thinking deltas are private reasoning and are skipped.
			else if (streamEvent.TryPickContentBlockDelta(out var blockDelta)
				&& blockDelta.Delta.TryPickText(out var textDelta))
			{
				text.Append(textDelta.Text);
				yield return new ChatStreamEvent.TextDelta(textDelta.Text);
			}
			// message_delta arrives at the end with the response-side metadata:
			// why generation stopped and what the output cost.
			else if (streamEvent.TryPickDelta(out var messageDelta))
			{
				stopReason = MapStopReason(messageDelta.Delta.StopReason);
				outputTokens = messageDelta.Usage.OutputTokens;
			}
		}

		yield return new ChatStreamEvent.Completed(new ChatResponse
		{
			Text = text.ToString(),
			StopReason = stopReason,
			Usage = new TokenUsage(inputTokens, outputTokens),
			Model = servedByModel,
		});
	}

	// One attempt only: retry policy lives in StructuredRetryChatModel so it
	// is provider-neutral and unit-testable. This method's job is the
	// provider mechanics - constrain, call, validate, or throw with the
	// evidence attached.
	public async Task<StructuredResponse<T>> CompleteStructuredAsync<T>(
		ChatRequest request,
		CancellationToken cancellationToken = default)
	{
		var schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
			LlmJson.SchemaFor<T>().ToJsonString())!;

		var message = await client.Messages.Create(
			BuildParams(request, schema), cancellationToken: cancellationToken);
		var response = MapResponse(message);

		// A refusal or truncation can't produce schema-valid JSON - surface
		// the reason rather than a bare parse error.
		if (response.StopReason != ChatStopReason.EndTurn)
		{
			throw new StructuredOutputException(
				$"Model stopped with {response.StopReason} instead of completing structured output.",
				response);
		}

		string validationError;
		try
		{
			var value = JsonSerializer.Deserialize<T>(response.Text, LlmJson.SerializerOptions);
			if (value is not null)
			{
				return new StructuredResponse<T>(value, response);
			}
			validationError = "response deserialized to null";
		}
		catch (JsonException ex)
		{
			validationError = ex.Message;
		}

		throw new StructuredOutputException(
			$"Structured output failed validation: {validationError}",
			response);
	}

	private MessageCreateParams BuildParams(
		ChatRequest request,
		Dictionary<string, JsonElement>? outputSchema = null) => new()
	{
		Model = model,
		MaxTokens = request.MaxTokens,
		OutputConfig = outputSchema is null
			? null
			: new OutputConfig { Format = new JsonOutputFormat { Schema = outputSchema } },
		System = request.SystemPrompt is { } systemPrompt
			? (MessageCreateParamsSystem)systemPrompt
			: null,
		// Adaptive thinking: the model decides per-request whether to reason
		// privately before answering. Omitting this runs with thinking off.
		Thinking = useAdaptiveThinking ? (ThinkingConfigParam)new ThinkingConfigAdaptive() : null,
		Messages = request.Messages
			.Select(m => new MessageParam
			{
				Role = m.Role == ChatRole.User ? Role.User : Role.Assistant,
				Content = m.Content,
			})
			.ToList(),
	};

	// The SDK's stop-reason is an ApiEnum wrapper whose ToString() is NOT the
	// wire value ("end_turn"); it does support equality against the wire
	// strings, so map that way.
	private static ChatStopReason MapStopReason(ApiEnum<string, StopReason>? stopReason) =>
		stopReason == "end_turn" ? ChatStopReason.EndTurn :
		stopReason == "max_tokens" ? ChatStopReason.MaxTokens :
		stopReason == "refusal" ? ChatStopReason.Refusal :
		ChatStopReason.Other;
}
