using Discovery.Eval;
using Xunit.Abstractions;

namespace Discovery.Eval.Tests;

[Collection(EvalStackCollection.Name)]
public class AnswerEvalTests(EvalStackFixture fixture, ITestOutputHelper output)
{
	[FullEvalFact]
	public async Task Full_pipeline_meets_quality_thresholds_over_the_golden_set()
	{
		var evaluator = new AnswerEvaluator(fixture.BuildProductionAnswerer(), fixture.BuildJudge());
		var report = await evaluator.RunAsync(EvalStackFixture.EvalMatterId, GoldenSet.LoadDefault());

		output.WriteLine($"cases:                   {report.Cases.Count}");
		output.WriteLine($"refusal correctness:     {report.RefusalCorrectnessRate:F3}");
		output.WriteLine($"false refusal rate:      {report.FalseRefusalRate:F3}");
		output.WriteLine($"groundedness:            {report.GroundednessRate:F3}");
		output.WriteLine("");

		foreach (var c in report.Cases.Where(c => !c.RefusalCorrect))
		{
			output.WriteLine($"REFUSAL-WRONG {c.QuestionId} (answerable={c.Answerable}, answered={c.Answered}): {Truncate(c.AnswerText)}");
		}
		foreach (var c in report.Cases.Where(c => c.FullyGrounded == false))
		{
			output.WriteLine($"UNGROUNDED {c.QuestionId}: claims [{string.Join(" | ", c.UnsupportedClaims)}] in: {Truncate(c.AnswerText)}");
		}

		// Ratchet thresholds - set just under the measured baseline recorded
		// in docs/EVALUATION.md, so regressions fail the build.
		Assert.True(report.RefusalCorrectnessRate >= 0.80,
			$"refusal correctness regressed: {report.RefusalCorrectnessRate:F3}");
		Assert.True(report.FalseRefusalRate <= 0.10,
			$"false refusal rate regressed: {report.FalseRefusalRate:F3}");
		Assert.True(report.GroundednessRate >= 0.85,
			$"groundedness regressed: {report.GroundednessRate:F3}");
	}

	private static string Truncate(string text) =>
		text.Length <= 160 ? text : text[..160] + "...";
}
