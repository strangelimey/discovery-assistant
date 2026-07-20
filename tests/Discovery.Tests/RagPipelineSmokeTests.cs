using System.Net.Sockets;
using Anthropic;
using Discovery.Core;
using Discovery.Data;
using Discovery.Llm;
using Discovery.Rag;
using Microsoft.EntityFrameworkCore;

namespace Discovery.Tests;

/// <summary>Needs everything: both API keys and the local Postgres container.</summary>
public sealed class FullStackFactAttribute : FactAttribute
{
	public FullStackFactAttribute()
	{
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

[Collection(PostgresCollection.Name)]
public class RagPipelineSmokeTests
{
	[FullStackFact]
	public async Task Ingests_documents_and_answers_a_question_with_citations()
	{
		// Compose the entire production stack by hand (the API's DI container
		// will do exactly this in the next step).
		await using var db = new DiscoveryDbContext(
			new DbContextOptionsBuilder<DiscoveryDbContext>()
				.UseNpgsql(
					"Host=localhost;Port=5432;Database=discovery;Username=discovery;Password=discovery_dev",
					npgsql => npgsql.UseVector())
				.Options);

		var embedder = new OpenAIEmbeddingModel(new HttpClient(), new OpenAIEmbeddingOptions
		{
			ApiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY")!,
		});
		IChatModel chatModel = new StructuredRetryChatModel(
			new AnthropicChatModel(new AnthropicClient(), "claude-opus-4-8"));

		var store = new EfIngestionStore(db);
		var ingestor = new DocumentIngestor(embedder, store);
		var retriever = new ChunkRetriever(embedder, new PgVectorSimilaritySearch(db));
		var answerer = new RagQuestionAnswerer(retriever, chatModel);

		var matter = new Matter
		{
			Id = Guid.NewGuid(),
			Name = "rag-pipeline-smoke-test",
			CreatedAt = DateTimeOffset.UtcNow,
		};
		await store.EnsureMatterAsync(matter);

		try
		{
			await ingestor.IngestAsync(matter.Id, "board-minutes.txt",
				"Minutes of the board meeting, 14 March. The acquisition of the Meridian pipeline " +
				"network was discussed at length. After review of the fairness opinion, the " +
				"transaction was approved by Rebecca Marsh, Chief Financial Officer, subject to " +
				"regulatory clearance.");

			await ingestor.IngestAsync(matter.Id, "relocation-memo.txt",
				"Facilities update: the Houston office relocation to the Smith Street tower is " +
				"scheduled for the last weekend of September. Desk assignments will follow.");

			await ingestor.IngestAsync(matter.Id, "catering-note.txt",
				"Reminder: the quarterly all-hands will be catered by the usual vendor. Dietary " +
				"requirements should be submitted by Friday.");

			var answer = await answerer.AnswerAsync(matter.Id, "Who approved the Meridian pipeline acquisition?");

			Assert.True(answer.Answered, $"expected an answer, got refusal: {answer.Text}");
			Assert.Contains("Marsh", answer.Text);
			Assert.NotEmpty(answer.Citations);
			Assert.All(answer.Citations, c => Assert.Equal("board-minutes.txt", c.DocumentSourceRef));
		}
		finally
		{
			await db.Matters.Where(m => m.Id == matter.Id).ExecuteDeleteAsync();
		}
	}
}
