using System.Net;
using System.Text;
using Discovery.Llm;

namespace Discovery.Tests;

public class OpenAIEmbeddingModelTests
{
	/// <summary>Canned-response handler that captures the request for assertions.</summary>
	private sealed class StubHandler(HttpStatusCode status, string responseBody) : HttpMessageHandler
	{
		public HttpRequestMessage? Request { get; private set; }
		public string? RequestBody { get; private set; }

		protected override async Task<HttpResponseMessage> SendAsync(
			HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Request = request;
			RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
			return new HttpResponseMessage(status)
			{
				Content = new StringContent(responseBody, Encoding.UTF8, "application/json"),
			};
		}
	}

	private static OpenAIEmbeddingOptions Options(int dimensions = 3) => new()
	{
		ApiKey = "test-key",
		Model = "text-embedding-3-small",
		Dimensions = dimensions,
	};

	[Fact]
	public async Task Sends_model_inputs_and_auth_and_parses_vectors_in_index_order()
	{
		// Deliberately out of order: index must win, not array position.
		const string body = """
			{
				"data": [
					{"index": 1, "embedding": [0.4, 0.5, 0.6]},
					{"index": 0, "embedding": [0.1, 0.2, 0.3]}
				],
				"model": "text-embedding-3-small",
				"usage": {"prompt_tokens": 12}
			}
			""";
		var handler = new StubHandler(HttpStatusCode.OK, body);
		var model = new OpenAIEmbeddingModel(new HttpClient(handler), Options());

		var result = await model.EmbedAsync(["first text", "second text"]);

		Assert.Equal("Bearer", handler.Request!.Headers.Authorization!.Scheme);
		Assert.Equal("test-key", handler.Request.Headers.Authorization.Parameter);
		Assert.Contains("\"first text\"", handler.RequestBody);
		Assert.Contains("\"text-embedding-3-small\"", handler.RequestBody);
		Assert.Contains("\"dimensions\":3", handler.RequestBody);

		Assert.Equal(2, result.Vectors.Count);
		Assert.Equal([0.1f, 0.2f, 0.3f], result.Vectors[0]);
		Assert.Equal([0.4f, 0.5f, 0.6f], result.Vectors[1]);
		Assert.Equal(12, result.InputTokens);
	}

	[Fact]
	public async Task Empty_input_returns_empty_result_without_calling_the_api()
	{
		var handler = new StubHandler(HttpStatusCode.InternalServerError, "should never be called");
		var model = new OpenAIEmbeddingModel(new HttpClient(handler), Options());

		var result = await model.EmbedAsync([]);

		Assert.Empty(result.Vectors);
		Assert.Null(handler.Request);
	}

	[Fact]
	public async Task Api_errors_surface_with_status_and_body()
	{
		var handler = new StubHandler(HttpStatusCode.Unauthorized, """{"error": {"message": "bad key"}}""");
		var model = new OpenAIEmbeddingModel(new HttpClient(handler), Options());

		var ex = await Assert.ThrowsAsync<HttpRequestException>(() => model.EmbedAsync(["text"]));

		Assert.Contains("401", ex.Message);
		Assert.Contains("bad key", ex.Message);
	}

	[Fact]
	public async Task Wrong_dimensionality_is_rejected()
	{
		const string body = """
			{
				"data": [{"index": 0, "embedding": [0.1, 0.2]}],
				"model": "text-embedding-3-small",
				"usage": {"prompt_tokens": 3}
			}
			""";
		var handler = new StubHandler(HttpStatusCode.OK, body);
		var model = new OpenAIEmbeddingModel(new HttpClient(handler), Options(dimensions: 3));

		await Assert.ThrowsAsync<HttpRequestException>(() => model.EmbedAsync(["text"]));
	}
}
