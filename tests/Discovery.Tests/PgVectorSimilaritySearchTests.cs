using Discovery.Data;
using Microsoft.EntityFrameworkCore;
using Pgvector;

namespace Discovery.Tests;

[Collection(PostgresCollection.Name)]
public class PgVectorSimilaritySearchTests
{
	private static DiscoveryDbContext CreateContext() => new(
		new DbContextOptionsBuilder<DiscoveryDbContext>()
			.UseNpgsql(
				"Host=localhost;Port=5432;Database=discovery;Username=discovery;Password=discovery_dev",
				npgsql => npgsql.UseVector())
			.Options);

	private static Vector AxisVector(int axis, float value = 1f)
	{
		var values = new float[DiscoveryDbContext.EmbeddingDimensions];
		values[axis] = value;
		return new Vector(values);
	}

	private static float[] AxisQuery(int axis)
	{
		var values = new float[DiscoveryDbContext.EmbeddingDimensions];
		values[axis] = 1f;
		return values;
	}

	[PostgresFact]
	public async Task Returns_nearest_chunks_with_similarity_and_never_crosses_matters()
	{
		await using var db = CreateContext();

		MatterRow MakeMatter(string name) =>
			new() { Id = Guid.NewGuid(), Name = name, CreatedAt = DateTimeOffset.UtcNow };
		var matterA = MakeMatter("matter-a");
		var matterB = MakeMatter("matter-b");

		DocumentRow MakeDocument(Guid matterId, string sourceRef) => new()
		{
			Id = Guid.NewGuid(),
			MatterId = matterId,
			SourceRef = sourceRef,
			Content = "irrelevant",
			IngestedAt = DateTimeOffset.UtcNow,
		};
		var documentA = MakeDocument(matterA.Id, "a-memo.txt");
		var documentB = MakeDocument(matterB.Id, "b-memo.txt");

		ChunkRow MakeChunk(Guid documentId, int index, Vector embedding) => new()
		{
			Id = Guid.NewGuid(),
			DocumentId = documentId,
			Index = index,
			StartOffset = 0,
			Text = $"chunk {index}",
			Embedding = embedding,
		};

		db.Matters.AddRange(matterA, matterB);
		db.Documents.AddRange(documentA, documentB);
		db.Chunks.AddRange(
			MakeChunk(documentA.Id, 0, AxisVector(axis: 0)),        // exact match for the query
			MakeChunk(documentA.Id, 1, AxisVector(axis: 500)),      // unrelated, same matter
			MakeChunk(documentB.Id, 0, AxisVector(axis: 0)));       // PERFECT match - but wrong matter
		await db.SaveChangesAsync();

		try
		{
			var search = new PgVectorSimilaritySearch(db);
			var results = await search.FindNearestAsync(matterA.Id, AxisQuery(axis: 0), topK: 10);

			// Both matter-A chunks, ranked; the matter-B chunk is absent even
			// though it matches the query perfectly. Isolation beats relevance.
			Assert.Equal(2, results.Count);
			Assert.All(results, r => Assert.Equal("a-memo.txt", r.DocumentSourceRef));
			Assert.Equal(0, results[0].Chunk.Index);
			Assert.Equal(1.0, results[0].Similarity, precision: 3); // identical direction
			Assert.Equal(0.0, results[1].Similarity, precision: 3); // orthogonal
		}
		finally
		{
			db.Matters.RemoveRange(matterA, matterB);
			await db.SaveChangesAsync();
		}
	}
}
