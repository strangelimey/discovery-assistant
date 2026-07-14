using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;

namespace Discovery.Llm;

/// <summary>
/// Decorator recording latency, token usage, and dollar cost for every model
/// call, on every path - plain, streamed, and structured, successes AND
/// failures. Compose it directly around the provider adapter
/// (retry -> instrumented -> provider) so each retry attempt is costed
/// individually rather than hidden inside a policy.
/// </summary>
public sealed class InstrumentedChatModel(
	IChatModel inner,
	ModelPricing pricing,
	ILogger<InstrumentedChatModel> logger) : IChatModel
{
	public async Task<ChatResponse> CompleteAsync(ChatRequest request, CancellationToken cancellationToken = default)
	{
		var stopwatch = Stopwatch.StartNew();
		try
		{
			var response = await inner.CompleteAsync(request, cancellationToken);
			Log("complete", response, stopwatch.Elapsed, firstTokenAt: null);
			return response;
		}
		catch (StructuredOutputException ex)
		{
			Log("complete:invalid", ex.Response, stopwatch.Elapsed, firstTokenAt: null);
			throw;
		}
	}

	public async IAsyncEnumerable<ChatStreamEvent> StreamAsync(
		ChatRequest request,
		[EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		var stopwatch = Stopwatch.StartNew();
		TimeSpan? firstTokenAt = null;

		await foreach (var streamEvent in inner.StreamAsync(request, cancellationToken))
		{
			if (streamEvent is ChatStreamEvent.TextDelta)
			{
				firstTokenAt ??= stopwatch.Elapsed;
			}
			else if (streamEvent is ChatStreamEvent.Completed completed)
			{
				Log("stream", completed.Response, stopwatch.Elapsed, firstTokenAt);
			}

			yield return streamEvent;
		}
	}

	public async Task<StructuredResponse<T>> CompleteStructuredAsync<T>(
		ChatRequest request,
		CancellationToken cancellationToken = default)
	{
		var stopwatch = Stopwatch.StartNew();
		try
		{
			var result = await inner.CompleteStructuredAsync<T>(request, cancellationToken);
			Log("structured", result.Envelope, stopwatch.Elapsed, firstTokenAt: null);
			return result;
		}
		catch (StructuredOutputException ex)
		{
			// A failed attempt still consumed tokens - it must still be costed.
			Log("structured:invalid", ex.Response, stopwatch.Elapsed, firstTokenAt: null);
			throw;
		}
	}

	private void Log(string operation, ChatResponse response, TimeSpan elapsed, TimeSpan? firstTokenAt) =>
		logger.LogInformation(
			"LLM {Operation} model={Model} stop={StopReason} latencyMs={LatencyMs} firstTokenMs={FirstTokenMs} inputTokens={InputTokens} outputTokens={OutputTokens} costUsd={CostUsd}",
			operation,
			response.Model,
			response.StopReason,
			(long)elapsed.TotalMilliseconds,
			firstTokenAt is { } t ? (long)t.TotalMilliseconds : null,
			response.Usage.InputTokens,
			response.Usage.OutputTokens,
			pricing.CostUsdFor(response.Usage));
}
