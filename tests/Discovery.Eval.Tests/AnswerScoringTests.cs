using Discovery.Llm;

namespace Discovery.Eval.Tests;

public class GroundednessJudgeTests
{
	[Fact]
	public async Task Sends_passages_and_answer_and_returns_the_verdict()
	{
		var judgeModel = new FakeJudgeModel();
		judgeModel.StructuredResults.Enqueue(new StructuredResponse<GroundednessVerdict>(
			new GroundednessVerdict(FullyGrounded: false, ["The deal closed in October."]),
			FakeJudgeModel.Envelope()));

		var judge = new GroundednessJudge(judgeModel);
		var verdict = await judge.JudgeAsync(
			[TestData.Chunk("Rebecca Marsh approved the deal.")],
			"Rebecca Marsh approved it and the deal closed in October.");

		Assert.False(verdict.FullyGrounded);
		Assert.Single(verdict.UnsupportedClaims);

		var request = Assert.Single(judgeModel.Requests);
		var prompt = Assert.Single(request.Messages).Content;
		Assert.Contains("[1] Rebecca Marsh approved the deal.", prompt);
		Assert.Contains("Rebecca Marsh approved it and the deal closed in October.", prompt);
		Assert.Contains("NOT supported", request.SystemPrompt);
	}
}

public class AnswerEvaluatorTests
{
	private static GoldenQuestion Answerable(string id, string question) =>
		new(id, question, true, ["doc.txt"], "ref answer");

	private static GoldenQuestion Unanswerable(string id, string question) =>
		new(id, question, false, []);

	private static GroundednessJudge JudgeReturning(params GroundednessVerdict[] verdicts)
	{
		var model = new FakeJudgeModel();
		foreach (var verdict in verdicts)
		{
			model.StructuredResults.Enqueue(new StructuredResponse<GroundednessVerdict>(
				verdict, FakeJudgeModel.Envelope()));
		}
		return new GroundednessJudge(model);
	}

	[Fact]
	public async Task Scores_refusal_correctness_on_both_sides()
	{
		var answerer = new FakeAnswerer(question => question.Contains("unanswerable")
			? TestData.Answered("hallucinated!", TestData.Chunk("weak context"))  // SHOULD have refused
			: TestData.Refused());                                                // SHOULD have answered

		var evaluator = new AnswerEvaluator(answerer, JudgeReturning(
			new GroundednessVerdict(false, ["hallucinated!"])));

		var report = await evaluator.RunAsync(Guid.NewGuid(),
		[
			Answerable("a1", "answerable question"),
			Unanswerable("u1", "unanswerable question"),
		]);

		Assert.Equal(0.0, report.RefusalCorrectnessRate); // the unanswerable got answered
		Assert.Equal(1.0, report.FalseRefusalRate);       // the answerable got refused
		Assert.All(report.Cases, c => Assert.False(c.RefusalCorrect));
	}

	[Fact]
	public async Task Judges_only_answered_results_and_aggregates_groundedness()
	{
		var answerer = new FakeAnswerer(question => question.Contains("q1")
			? TestData.Answered("grounded answer", TestData.Chunk("supporting text"))
			: question.Contains("q2")
				? TestData.Answered("partly invented answer", TestData.Chunk("some text"))
				: TestData.Refused());

		var evaluator = new AnswerEvaluator(answerer, JudgeReturning(
			new GroundednessVerdict(true, []),
			new GroundednessVerdict(false, ["the invented part"])));

		var report = await evaluator.RunAsync(Guid.NewGuid(),
		[
			Answerable("a1", "q1 first"),
			Answerable("a2", "q2 second"),
			Unanswerable("u1", "off-corpus"),
		]);

		Assert.Equal(0.5, report.GroundednessRate);        // one grounded of two judged
		Assert.Equal(1.0, report.RefusalCorrectnessRate);  // the unanswerable was refused
		Assert.Equal(0.0, report.FalseRefusalRate);

		var refusedCase = report.Cases.Single(c => c.QuestionId == "u1");
		Assert.Null(refusedCase.FullyGrounded); // refusals are never judged
	}

	[Fact]
	public async Task Perfect_run_scores_perfectly()
	{
		var answerer = new FakeAnswerer(question => question.Contains("off-corpus")
			? TestData.Refused()
			: TestData.Answered("good answer", TestData.Chunk("support")));

		var evaluator = new AnswerEvaluator(answerer, JudgeReturning(
			new GroundednessVerdict(true, [])));

		var report = await evaluator.RunAsync(Guid.NewGuid(),
		[
			Answerable("a1", "on-corpus question"),
			Unanswerable("u1", "off-corpus question"),
		]);

		Assert.Equal(1.0, report.RefusalCorrectnessRate);
		Assert.Equal(0.0, report.FalseRefusalRate);
		Assert.Equal(1.0, report.GroundednessRate);
	}
}
