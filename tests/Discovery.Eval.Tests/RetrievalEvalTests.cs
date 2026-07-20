using Discovery.Eval;
using Xunit.Abstractions;

namespace Discovery.Eval.Tests;

[Collection(EvalStackCollection.Name)]
public class RetrievalEvalTests(EvalStackFixture fixture, ITestOutputHelper output)
{
	[EvalFact]
	public async Task Retrieval_meets_quality_thresholds_over_the_golden_set()
	{
		var evaluator = new RetrievalEvaluator(fixture.RawRetriever, topK: 5);
		var report = await evaluator.RunAsync(EvalStackFixture.EvalMatterId, GoldenSet.LoadDefault());

		output.WriteLine($"cases: {report.Cases.Count}");
		output.WriteLine($"mean precision@5: {report.MeanPrecision:F3}");
		output.WriteLine($"mean recall@5:    {report.MeanRecall:F3}");
		output.WriteLine($"full-recall rate: {report.FullRecallRate:F3}");
		output.WriteLine("");

		foreach (var c in report.Cases.Where(c => !c.FullRecall))
		{
			output.WriteLine($"MISS {c.QuestionId}: expected [{string.Join(", ", c.ExpectedSources)}] " +
				$"got [{string.Join(", ", c.RetrievedSources)}]");
		}

		// Thresholds are a ratchet: set just under the measured baseline so
		// any regression fails the build. Baseline documented in EVALUATION.md.
		Assert.True(report.MeanRecall >= 0.85, $"mean recall regressed: {report.MeanRecall:F3}");
		Assert.True(report.FullRecallRate >= 0.80, $"full-recall rate regressed: {report.FullRecallRate:F3}");
		Assert.True(report.MeanPrecision >= 0.30, $"mean precision regressed: {report.MeanPrecision:F3}");
	}
}
