using Discovery.Core;
using Discovery.Llm;
using Discovery.Rag;
using Discovery.Tests.Fakes;

namespace Discovery.Tests;

public class ChunkRetrieverTests
{
	private sealed class FakeSimilaritySearch : ISimilaritySearch
	{
		public Guid? MatterId { get; private set; }
		public float[]? QueryEmbedding { get; private set; }
		public int TopK { get; private set; }
		public IReadOnlyList<ScoredChunk> Results { get; set; } = [];

		public Task<IReadOnlyList<ScoredChunk>> FindNearestAsync(
			Guid matterId, float[] queryEmbedding, int topK, CancellationToken cancellationToken = default)
		{
			MatterId = matterId;
			QueryEmbedding = queryEmbedding;
			TopK = topK;
			return Task.FromResult(Results);
		}
	}

	[Fact]
	public async Task Embeds_the_question_and_searches_with_its_vector()
	{
		var embedder = new FakeEmbeddingModel { VectorFor = _ => [0.1f, 0.2f, 0.3f, 0.4f] };
		var search = new FakeSimilaritySearch
		{
			Results =
			[
				new ScoredChunk(
					new Chunk { Id = Guid.NewGuid(), DocumentId = Guid.NewGuid(), Index = 0, StartOffset = 0, Text = "hit" },
					"memo.txt",
					0.9),
			],
		};
		var retriever = new ChunkRetriever(embedder, search);
		var matterId = Guid.NewGuid();

		var results = await retriever.RetrieveAsync(matterId, "who approved the deal?", topK: 5);

		var batch = Assert.Single(embedder.Batches);
		Assert.Equal("who approved the deal?", Assert.Single(batch));
		Assert.Equal(matterId, search.MatterId);
		Assert.NotNull(search.QueryEmbedding);
		Assert.Equal([0.1f, 0.2f, 0.3f, 0.4f], search.QueryEmbedding);
		Assert.Equal(5, search.TopK);
		Assert.Equal("hit", Assert.Single(results).Chunk.Text);
	}
}
