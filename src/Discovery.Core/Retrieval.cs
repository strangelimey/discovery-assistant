namespace Discovery.Core;

/// <summary>
/// A chunk that came back from similarity search, with where it came from
/// (for citations) and how well it matched (cosine similarity, 1 = identical
/// direction, 0 = unrelated - the raw material for refusal thresholds in M3).
/// </summary>
public sealed record ScoredChunk(Chunk Chunk, string DocumentSourceRef, double Similarity);

/// <summary>
/// Vector-level search: nearest stored chunks to a query embedding, ALWAYS
/// scoped to one matter. Implemented by the data layer (pgvector); the
/// matterId parameter existing at this level is deliberate - cross-matter
/// search is unrepresentable, not merely discouraged.
/// </summary>
public interface ISimilaritySearch
{
	Task<IReadOnlyList<ScoredChunk>> FindNearestAsync(
		Guid matterId, float[] queryEmbedding, int topK, CancellationToken cancellationToken = default);
}

/// <summary>
/// Question-level retrieval: natural-language question in, best-matching
/// chunks out. Implemented by the RAG pipeline (embed, then search); consumed
/// by answering (M2), the agent's search_documents tool (M5), and the eval
/// harness (M4).
/// </summary>
public interface IChunkRetriever
{
	Task<IReadOnlyList<ScoredChunk>> RetrieveAsync(
		Guid matterId, string question, int topK, CancellationToken cancellationToken = default);
}
