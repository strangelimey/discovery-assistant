using Discovery.Core;
using Discovery.Guardrails;
using Discovery.Rag;
using Discovery.Tests.Fakes;

namespace Discovery.Tests;

public class SimilarityFloorRetrieverTests
{
	private sealed class FakeRetriever(IReadOnlyList<ScoredChunk> results) : IChunkRetriever
	{
		public int Calls { get; private set; }

		public Task<IReadOnlyList<ScoredChunk>> RetrieveAsync(
			Guid matterId, string question, int topK, CancellationToken cancellationToken = default)
		{
			Calls++;
			return Task.FromResult(results);
		}
	}

	private static ScoredChunk Scored(double similarity, string text = "chunk") => new(
		new Chunk
		{
			Id = Guid.NewGuid(),
			DocumentId = Guid.NewGuid(),
			Index = 0,
			StartOffset = 0,
			Text = text,
		},
		"doc.txt",
		similarity);

	[Fact]
	public async Task Drops_chunks_below_the_floor_and_keeps_the_rest()
	{
		var inner = new FakeRetriever([Scored(0.82), Scored(0.41), Scored(0.12)]);
		var guarded = new SimilarityFloorRetriever(inner, new GuardrailOptions { MinSimilarity = 0.25 });

		var results = await guarded.RetrieveAsync(Guid.NewGuid(), "question", topK: 5);

		Assert.Equal(2, results.Count);
		Assert.All(results, r => Assert.True(r.Similarity >= 0.25));
	}

	[Fact]
	public async Task All_weak_chunks_yield_an_empty_result()
	{
		var inner = new FakeRetriever([Scored(0.18), Scored(0.09), Scored(0.02)]);
		var guarded = new SimilarityFloorRetriever(inner, new GuardrailOptions { MinSimilarity = 0.25 });

		var results = await guarded.RetrieveAsync(Guid.NewGuid(), "off-corpus question", topK: 5);

		Assert.Empty(results);
	}

	[Fact]
	public async Task Composed_with_the_answerer_weak_retrieval_refuses_without_a_model_call()
	{
		// The full guarded read path: floor filters everything out, and the
		// answerer's empty-retrieval gate refuses before Claude is touched.
		var inner = new FakeRetriever([Scored(0.15, "barely related text")]);
		var guarded = new SimilarityFloorRetriever(inner, new GuardrailOptions { MinSimilarity = 0.25 });
		var chatModel = new FakeChatModel(); // empty structured queue: any call would throw
		var answerer = new RagQuestionAnswerer(guarded, chatModel);

		var answer = await answerer.AnswerAsync(Guid.NewGuid(), "Who approved the Raptor SPEs?");

		Assert.False(answer.Answered);
		Assert.Empty(answer.Citations);
		Assert.Empty(chatModel.Requests); // the guardrail saved the spend
		Assert.Equal(1, inner.Calls);
	}
}
