using System.Net.Sockets;
using Discovery.Data;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace Discovery.Tests;

/// <summary>Runs only when local Postgres (the dev container) is reachable; skips otherwise.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
	public PostgresFactAttribute()
	{
		try
		{
			using var client = new TcpClient();
			if (!client.ConnectAsync("localhost", 5432).Wait(500))
			{
				Skip = "Postgres is not reachable on localhost:5432 - run 'docker compose up -d'.";
			}
		}
		catch
		{
			Skip = "Postgres is not reachable on localhost:5432 - run 'docker compose up -d'.";
		}
	}
}

[Collection(PostgresCollection.Name)]
public class DiscoveryDbContextIntegrationTests
{
	private static DiscoveryDbContext CreateContext() => new(
		new DbContextOptionsBuilder<DiscoveryDbContext>()
			.UseNpgsql(
				"Host=localhost;Port=5432;Database=discovery;Username=discovery;Password=discovery_dev",
				npgsql => npgsql.UseVector())
			.Options);

	/// <summary>A 1536-dim vector pointing mostly along one axis - cheap, distinguishable test data.</summary>
	private static Vector AxisVector(int axis)
	{
		var values = new float[DiscoveryDbContext.EmbeddingDimensions];
		values[axis] = 1f;
		return new Vector(values);
	}

	[PostgresFact]
	public async Task Round_trips_chunks_and_orders_by_cosine_distance()
	{
		await using var db = CreateContext();

		var matter = new MatterRow { Id = Guid.NewGuid(), Name = "integration-test", CreatedAt = DateTimeOffset.UtcNow };
		var document = new DocumentRow
		{
			Id = Guid.NewGuid(),
			MatterId = matter.Id,
			SourceRef = "test.txt",
			Content = "irrelevant",
			IngestedAt = DateTimeOffset.UtcNow,
		};

		ChunkRow MakeChunk(int index, int axis) => new()
		{
			Id = Guid.NewGuid(),
			DocumentId = document.Id,
			Index = index,
			StartOffset = 0,
			Text = $"chunk {index}",
			Embedding = AxisVector(axis),
		};

		// Chunks 0 and 1 point along nearby axes 0 and 1; chunk 2 along axis 700.
		var chunks = new[] { MakeChunk(0, axis: 0), MakeChunk(1, axis: 1), MakeChunk(2, axis: 700) };

		db.Matters.Add(matter);
		db.Documents.Add(document);
		db.Chunks.AddRange(chunks);
		await db.SaveChangesAsync();

		try
		{
			// A query vector between axes 0 and 1: chunks 0 and 1 should be
			// nearest (equidistant), chunk 2 clearly farthest.
			var query = new float[DiscoveryDbContext.EmbeddingDimensions];
			query[0] = 1f;
			query[1] = 1f;
			var queryVector = new Vector(query);

			var ranked = await db.Chunks
				.Where(c => c.DocumentId == document.Id)
				.OrderBy(c => c.Embedding.CosineDistance(queryVector))
				.Select(c => c.Index)
				.ToListAsync();

			Assert.Equal(3, ranked.Count);
			Assert.Equal(2, ranked[^1]); // the axis-700 chunk is always last
		}
		finally
		{
			// Deleting the matter cascades to documents and chunks.
			db.Matters.Remove(matter);
			await db.SaveChangesAsync();
		}
	}
}
