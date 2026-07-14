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
public sealed class AnthropicChatModel(AnthropicClient client, string model) : IChatModel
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

	public async Task<StructuredResponse<T>> CompleteStructuredAsync<T>(
		ChatRequest request,
		CancellationToken cancellationToken = default)
	{
		var schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
			LlmJson.SchemaFor<T>().ToJsonString())!;

		var currentRequest = request;
		const int maxAttempts = 2;

		for (var attempt = 1; ; attempt++)
		{
			var parameters = BuildParams(currentRequest, schema);
			var message = await client.Messages.Create(parameters, cancellationToken: cancellationToken);
			var response = MapResponse(message);

			// A refusal or truncation can't produce schema-valid JSON, and
			// retrying the identical request won't fix either - fail fast
			// with the reason preserved.
			if (response.StopReason != ChatStopReason.EndTurn)
			{
				throw new StructuredOutputException(
					$"Model stopped with {response.StopReason} instead of completing structured output.",
					response.Text,
					response.StopReason);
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

			if (attempt >= maxAttempts)
			{
				throw new StructuredOutputException(
					$"Structured output still invalid after {maxAttempts} attempts: {validationError}",
					response.Text,
					response.StopReason);
			}

			// Typed retry: feed the model its own output and the concrete
			// validation error, then ask again.
			currentRequest = request with
			{
				Messages =
				[
					.. request.Messages,
					ChatMessage.Assistant(response.Text),
					ChatMessage.User(
						$"That response failed validation: {validationError}. " +
						"Respond again with ONLY a JSON object matching the schema."),
				],
			};
		}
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
		Thinking = new ThinkingConfigAdaptive(),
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
