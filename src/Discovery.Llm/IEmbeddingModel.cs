namespace Discovery.Llm;

/// <summary>
/// Result of one embedding call. Vectors come back in input order, one per
/// input text. Embeddings have no output tokens - you pay to read, not to
/// generate - so usage is input-only.
/// </summary>
public sealed record EmbeddingResult(IReadOnlyList<float[]> Vectors, long InputTokens, string Model);

/// <summary>
/// The port for turning text into vectors. Batch-first by design: ingestion
/// embeds thousands of chunks, and one call with 100 inputs is enormously
/// cheaper in latency (and rate limits) than 100 calls with one.
/// </summary>
public interface IEmbeddingModel
{
	/// <summary>Vector length this model produces. Retrieval storage must match it exactly.</summary>
	int Dimensions { get; }

	Task<EmbeddingResult> EmbedAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken = default);
}
