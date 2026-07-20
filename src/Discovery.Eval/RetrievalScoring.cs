using Discovery.Core;

namespace Discovery.Eval;

/// <summary>Retrieval quality for one golden question, scored at document level.</summary>
public sealed record RetrievalCaseResult(
	string QuestionId,
	IReadOnlyList<string> ExpectedSources,
	IReadOnlyList<string> RetrievedSources,
	double Precision,
	double Recall)
{
	public bool FullRecall => Recall >= 1.0;
}

public sealed record RetrievalReport(
	IReadOnlyList<RetrievalCaseResult> Cases,
	double MeanPrecision,
	double MeanRecall,
	double FullRecallRate);

public static class RetrievalScorer
{
	/// <summary>
	/// Document-level precision/recall: the golden set names source FILES, so
	/// that is the granularity we can honestly score. Precision = how much of
	/// what came back was relevant; recall = how much of what was needed came
	/// back. Recall is the metric that matters most here - a missing source
	/// document makes the right answer impossible downstream.
	/// </summary>
	public static RetrievalCaseResult Score(
		string questionId,
		IReadOnlyList<string> expectedSources,
		IReadOnlyList<ScoredChunk> retrieved)
	{
		var retrievedSources = retrieved
			.OrderByDescending(c => c.Similarity)
			.Select(c => c.DocumentSourceRef)
			.Distinct()
			.ToList();

		var expected = expectedSources.ToHashSet(StringComparer.OrdinalIgnoreCase);
		var hits = retrievedSources.Count(s => expected.Contains(s));

		return new RetrievalCaseResult(
			questionId,
			expectedSources,
			retrievedSources,
			Precision: retrievedSources.Count == 0 ? 0 : (double)hits / retrievedSources.Count,
			Recall: expected.Count == 0 ? 0 : (double)hits / expected.Count);
	}

	public static RetrievalReport Aggregate(IReadOnlyList<RetrievalCaseResult> cases) => new(
		cases,
		MeanPrecision: cases.Count == 0 ? 0 : cases.Average(c => c.Precision),
		MeanRecall: cases.Count == 0 ? 0 : cases.Average(c => c.Recall),
		FullRecallRate: cases.Count == 0 ? 0 : (double)cases.Count(c => c.FullRecall) / cases.Count);
}

/// <summary>
/// Drives retrieval over the answerable golden questions. Evaluates the RAW
/// retriever deliberately: these metrics answer "how good is the search?",
/// so the similarity-floor guardrail (a refusal-policy concern) stays out of
/// the measurement.
/// </summary>
public sealed class RetrievalEvaluator(IChunkRetriever retriever, int topK = 5)
{
	public async Task<RetrievalReport> RunAsync(
		Guid matterId,
		IEnumerable<GoldenQuestion> questions,
		CancellationToken cancellationToken = default)
	{
		var cases = new List<RetrievalCaseResult>();
		foreach (var question in questions.Where(q => q.Answerable))
		{
			var retrieved = await retriever.RetrieveAsync(
				matterId, question.Question, topK, cancellationToken);
			cases.Add(RetrievalScorer.Score(question.Id, question.ExpectedSources, retrieved));
		}
		return RetrievalScorer.Aggregate(cases);
	}
}
