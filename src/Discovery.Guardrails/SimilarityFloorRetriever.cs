using Discovery.Core;

namespace Discovery.Guardrails;

/// <summary>
/// Guardrail: retrieval confidence floor. Nearest-neighbour search ALWAYS
/// returns something - "nearest" is not "near". This decorator drops chunks
/// whose similarity is below the floor, so an off-corpus question yields an
/// empty result and the answering pipeline refuses BEFORE any model call,
/// rather than handing Claude weak evidence and hoping it declines.
/// </summary>
public sealed class SimilarityFloorRetriever(IChunkRetriever inner, GuardrailOptions options) : IChunkRetriever
{
	public async Task<IReadOnlyList<ScoredChunk>> RetrieveAsync(
		Guid matterId, string question, int topK, CancellationToken cancellationToken = default)
	{
		var retrieved = await inner.RetrieveAsync(matterId, question, topK, cancellationToken);
		return retrieved.Where(c => c.Similarity >= options.MinSimilarity).ToList();
	}
}
