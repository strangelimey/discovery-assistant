using Discovery.Core;
using Discovery.Llm;

namespace Discovery.Rag;

/// <summary>
/// The retrieval half of RAG: embed the question with the SAME model that
/// embedded the corpus (vectors from different models are incomparable),
/// then ask the store for the nearest chunks.
/// </summary>
public sealed class ChunkRetriever(IEmbeddingModel embeddingModel, ISimilaritySearch similaritySearch) : IChunkRetriever
{
	public async Task<IReadOnlyList<ScoredChunk>> RetrieveAsync(
		Guid matterId, string question, int topK, CancellationToken cancellationToken = default)
	{
		var embedded = await embeddingModel.EmbedAsync([question], cancellationToken);
		return await similaritySearch.FindNearestAsync(matterId, embedded.Vectors[0], topK, cancellationToken);
	}
}
