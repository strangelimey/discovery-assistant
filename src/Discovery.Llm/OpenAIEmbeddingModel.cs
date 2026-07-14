using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Discovery.Llm;

public sealed record OpenAIEmbeddingOptions
{
	public required string ApiKey { get; init; }
	public string Model { get; init; } = "text-embedding-3-small";
	public int Dimensions { get; init; } = 1536;
}

/// <summary>
/// IEmbeddingModel adapter for OpenAI's embeddings endpoint. Deliberately
/// raw HTTP (contrast with the SDK-based Anthropic adapter): the endpoint is
/// one POST with a trivial shape, and seeing the wire format beats hiding it.
/// </summary>
public sealed class OpenAIEmbeddingModel(HttpClient httpClient, OpenAIEmbeddingOptions options) : IEmbeddingModel
{
	private const string EndpointUrl = "https://api.openai.com/v1/embeddings";

	public int Dimensions => options.Dimensions;

	public async Task<EmbeddingResult> EmbedAsync(
		IReadOnlyList<string> inputs,
		CancellationToken cancellationToken = default)
	{
		if (inputs.Count == 0)
		{
			return new EmbeddingResult([], 0, options.Model);
		}

		using var request = new HttpRequestMessage(HttpMethod.Post, EndpointUrl);
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
		request.Content = JsonContent.Create(new EmbeddingRequest(options.Model, inputs, options.Dimensions));

		using var response = await httpClient.SendAsync(request, cancellationToken);
		if (!response.IsSuccessStatusCode)
		{
			var body = await response.Content.ReadAsStringAsync(cancellationToken);
			throw new HttpRequestException(
				$"OpenAI embeddings call failed with {(int)response.StatusCode}: {body}");
		}

		var payload = await response.Content.ReadFromJsonAsync<EmbeddingResponse>(cancellationToken)
			?? throw new HttpRequestException("OpenAI embeddings call returned an empty body.");

		// The API documents data[] as ordered, but each item carries its
		// index - trust the explicit contract, not the incidental one.
		var vectors = payload.Data
			.OrderBy(d => d.Index)
			.Select(d => d.Embedding)
			.ToArray();

		if (vectors.Length != inputs.Count)
		{
			throw new HttpRequestException(
				$"Expected {inputs.Count} embeddings, got {vectors.Length}.");
		}

		foreach (var vector in vectors)
		{
			if (vector.Length != options.Dimensions)
			{
				throw new HttpRequestException(
					$"Expected {options.Dimensions}-dimensional vectors, got {vector.Length}.");
			}
		}

		return new EmbeddingResult(vectors, payload.Usage.PromptTokens, payload.Model);
	}

	private sealed record EmbeddingRequest(
		[property: JsonPropertyName("model")] string Model,
		[property: JsonPropertyName("input")] IReadOnlyList<string> Input,
		[property: JsonPropertyName("dimensions")] int Dimensions);

	private sealed record EmbeddingResponse(
		[property: JsonPropertyName("data")] IReadOnlyList<EmbeddingDatum> Data,
		[property: JsonPropertyName("model")] string Model,
		[property: JsonPropertyName("usage")] EmbeddingUsage Usage);

	private sealed record EmbeddingDatum(
		[property: JsonPropertyName("index")] int Index,
		[property: JsonPropertyName("embedding")] float[] Embedding);

	private sealed record EmbeddingUsage(
		[property: JsonPropertyName("prompt_tokens")] long PromptTokens);
}
