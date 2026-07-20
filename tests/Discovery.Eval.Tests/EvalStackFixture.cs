using System.Net.Sockets;
using Discovery.Core;
using Discovery.Data;
using Discovery.Llm;
using Discovery.Rag;
using Microsoft.EntityFrameworkCore;

namespace Discovery.Eval.Tests;

/// <summary>Live-eval gate: needs OPENAI_API_KEY and local Postgres (Anthropic key checked separately where used).</summary>
public sealed class EvalFactAttribute : FactAttribute
{
	public EvalFactAttribute()
	{
		if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("OPENAI_API_KEY")))
		{
			Skip = "OPENAI_API_KEY is not set.";
			return;
		}
		try
		{
			using var client = new TcpClient();
			if (!client.ConnectAsync("localhost", 5432).Wait(500))
			{
				Skip = "Postgres is not reachable - run 'docker compose up -d'.";
			}
		}
		catch
		{
			Skip = "Postgres is not reachable - run 'docker compose up -d'.";
		}
	}
}

/// <summary>
/// Ingests the pinned eval corpus into a FIXED eval matter once per test run.
/// Ingestion is idempotent per (matter, sourceRef), so on a database that has
/// seen the corpus before (local dev) this is free - no re-embedding.
/// </summary>
public sealed class EvalStackFixture : IAsyncLifetime
{
	/// <summary>Stable across runs so local databases cache the embedded corpus.</summary>
	public static readonly Guid EvalMatterId = new("e7a1c0de-2026-40ea-8000-000000000001");

	public DiscoveryDbContext Db { get; private set; } = null!;
	public IEmbeddingModel Embedder { get; private set; } = null!;
	public IChunkRetriever RawRetriever { get; private set; } = null!;

	public async Task InitializeAsync()
	{
		Db = new DiscoveryDbContext(
			new DbContextOptionsBuilder<DiscoveryDbContext>()
				.UseNpgsql(
					"Host=localhost;Port=5432;Database=discovery;Username=discovery;Password=discovery_dev",
					npgsql => npgsql.UseVector())
				.Options);
		await Db.Database.MigrateAsync();

		Embedder = new OpenAIEmbeddingModel(new HttpClient(), new OpenAIEmbeddingOptions
		{
			ApiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")!,
		});

		var store = new EfIngestionStore(Db);
		await store.EnsureMatterAsync(new Matter
		{
			Id = EvalMatterId,
			Name = "eval-corpus",
			CreatedAt = DateTimeOffset.UtcNow,
		});

		var ingestor = new DocumentIngestor(Embedder, store);
		var corpusDir = Path.Combine(GoldenSet.FindEvalDirectory(), "corpus");
		foreach (var file in Directory.GetFiles(corpusDir, "*.txt").OrderBy(f => f))
		{
			await ingestor.IngestAsync(
				EvalMatterId,
				Path.GetFileName(file),
				await File.ReadAllTextAsync(file));
		}

		RawRetriever = new ChunkRetriever(Embedder, new PgVectorSimilaritySearch(Db));
	}

	public async Task DisposeAsync() => await Db.DisposeAsync();
}
