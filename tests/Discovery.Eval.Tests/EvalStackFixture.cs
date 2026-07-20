using System.Net.Sockets;
using Anthropic;
using Discovery.Core;
using Discovery.Data;
using Discovery.Guardrails;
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
/// Shares ONE EvalStackFixture across all eval test classes. Without this,
/// each class gets its own fixture instance, xunit runs classes in parallel,
/// and they race to insert the fixed eval matter (a duplicate-key failure on
/// any fresh database - CI found it; a warm local database never could).
/// </summary>
[CollectionDefinition(Name)]
public sealed class EvalStackCollection : ICollectionFixture<EvalStackFixture>
{
	public const string Name = "eval-stack";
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

		// Reload the cached type catalogue: it was captured at connection
		// open, before the migration's CREATE EXTENSION vector executed.
		var connection = (Npgsql.NpgsqlConnection)Db.Database.GetDbConnection();
		await connection.OpenAsync();
		await connection.ReloadTypesAsync();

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

	/// <summary>
	/// The production answering pipeline exactly as the API composes it:
	/// similarity floor on retrieval, citation enforcement on answers,
	/// redaction + typed retry around the chat model.
	/// </summary>
	public IQuestionAnswerer BuildProductionAnswerer()
	{
		var guardrails = new GuardrailOptions();
		var redactor = new PiiRedactor();
		IChatModel chatModel = new StructuredRetryChatModel(
			new RedactingChatModel(
				new AnthropicChatModel(new AnthropicClient(), "claude-opus-4-8"),
				redactor));

		var guardedRetriever = new SimilarityFloorRetriever(RawRetriever, guardrails);
		return new CitationEnforcingAnswerer(
			new RagQuestionAnswerer(guardedRetriever, chatModel));
	}

	/// <summary>The groundedness judge on the CHEAP model - it verifies, it doesn't generate.</summary>
	public GroundednessJudge BuildJudge() => new(
		new StructuredRetryChatModel(
			new AnthropicChatModel(new AnthropicClient(), "claude-haiku-4-5",
				useAdaptiveThinking: false)));
}

/// <summary>
/// Gate for the EXPENSIVE eval (54 frontier-model answers + judge calls,
/// ~$1.20/run): everything EvalFact needs, plus the Anthropic key, plus an
/// explicit RUN_FULL_EVAL=1 opt-in so it never fires by accident.
/// </summary>
public sealed class FullEvalFactAttribute : FactAttribute
{
	public FullEvalFactAttribute()
	{
		if (Environment.GetEnvironmentVariable("RUN_FULL_EVAL") != "1")
		{
			Skip = "RUN_FULL_EVAL is not set - the full answer eval spends real money and must be opted into.";
			return;
		}
		if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")))
		{
			Skip = "ANTHROPIC_API_KEY is not set.";
			return;
		}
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
