using Discovery.Core;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace Discovery.Data;

/// <summary>
/// ISimilaritySearch over pgvector: the OrderBy translates to the cosine
/// distance operator and runs INSIDE Postgres against the HNSW (hierarchical navigable small world) index - the
/// vectors never travel to the application.
/// </summary>
public sealed class PgVectorSimilaritySearch(DiscoveryDbContext db) : ISimilaritySearch
{
	public async Task<IReadOnlyList<ScoredChunk>> FindNearestAsync(
		Guid matterId, float[] queryEmbedding, int topK, CancellationToken cancellationToken = default)
	{
		var query = new Vector(queryEmbedding);

		var rows = await db.Chunks
			.Join(db.Documents, chunk => chunk.DocumentId, document => document.Id,
				(chunk, document) => new { chunk, document })
			.Where(x => x.document.MatterId == matterId)
			.OrderBy(x => x.chunk.Embedding.CosineDistance(query))
			.Take(topK)
			.Select(x => new
			{
				x.chunk,
				x.document.SourceRef,
				Distance = x.chunk.Embedding.CosineDistance(query),
			})
			.ToListAsync(cancellationToken);

		// pgvector returns cosine DISTANCE (0 = identical); callers reason in
		// SIMILARITY (1 = identical), so convert at the boundary.
		return rows
			.Select(r => new ScoredChunk(r.chunk.ToDomain(), r.SourceRef, 1 - r.Distance))
			.ToList();
	}
}
