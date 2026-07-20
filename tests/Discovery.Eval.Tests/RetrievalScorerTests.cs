using Discovery.Core;
using Discovery.Eval;

namespace Discovery.Eval.Tests;

public class RetrievalScorerTests
{
	private static ScoredChunk Chunk(string sourceRef, double similarity) => new(
		new Chunk
		{
			Id = Guid.NewGuid(),
			DocumentId = Guid.NewGuid(),
			Index = 0,
			StartOffset = 0,
			Text = "text",
		},
		sourceRef,
		similarity);

	[Fact]
	public void Perfect_retrieval_scores_one_on_both_metrics()
	{
		var result = RetrievalScorer.Score("q", ["a.txt"], [Chunk("a.txt", 0.9), Chunk("a.txt", 0.8)]);

		Assert.Equal(1.0, result.Precision);
		Assert.Equal(1.0, result.Recall);
		Assert.True(result.FullRecall);
	}

	[Fact]
	public void Irrelevant_documents_cost_precision_not_recall()
	{
		var result = RetrievalScorer.Score("q", ["a.txt"],
			[Chunk("a.txt", 0.9), Chunk("noise1.txt", 0.5), Chunk("noise2.txt", 0.4)]);

		Assert.Equal(1.0 / 3, result.Precision, precision: 5);
		Assert.Equal(1.0, result.Recall);
	}

	[Fact]
	public void Missing_an_expected_source_costs_recall()
	{
		var result = RetrievalScorer.Score("q", ["a.txt", "b.txt"], [Chunk("a.txt", 0.9)]);

		Assert.Equal(1.0, result.Precision);
		Assert.Equal(0.5, result.Recall);
		Assert.False(result.FullRecall);
	}

	[Fact]
	public void Empty_retrieval_scores_zero()
	{
		var result = RetrievalScorer.Score("q", ["a.txt"], []);

		Assert.Equal(0.0, result.Precision);
		Assert.Equal(0.0, result.Recall);
	}

	[Fact]
	public void Duplicate_chunks_from_one_document_count_once()
	{
		var result = RetrievalScorer.Score("q", ["a.txt"],
			[Chunk("a.txt", 0.9), Chunk("a.txt", 0.85), Chunk("b.txt", 0.5)]);

		Assert.Equal(0.5, result.Precision); // a.txt and b.txt, one relevant
	}

	[Fact]
	public void Aggregate_averages_cases_and_counts_full_recall()
	{
		var report = RetrievalScorer.Aggregate(
		[
			RetrievalScorer.Score("q1", ["a.txt"], [Chunk("a.txt", 0.9)]),
			RetrievalScorer.Score("q2", ["b.txt"], [Chunk("c.txt", 0.9)]),
		]);

		Assert.Equal(0.5, report.MeanPrecision);
		Assert.Equal(0.5, report.MeanRecall);
		Assert.Equal(0.5, report.FullRecallRate);
	}
}
