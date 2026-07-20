using System.Text;
using Discovery.Core;
using Discovery.Llm;

namespace Discovery.Eval;

/// <summary>The judge's verdict on one answer: grounded, or which claims float free.</summary>
public sealed record GroundednessVerdict(bool FullyGrounded, string[] UnsupportedClaims);

/// <summary>
/// LLM-as-judge for groundedness: "is every claim in this answer supported by
/// these passages?" is a language-understanding question, so a model checks
/// it - a CHEAP one (the judge verifies, it doesn't generate), injected via
/// the same IChatModel port as everything else, so tests can fake it and the
/// judge's own output is schema-constrained.
/// </summary>
public sealed class GroundednessJudge(IChatModel judgeModel)
{
	private const string SystemPrompt =
		"You are verifying the groundedness of an answer produced by a document-review system. " +
		"You will receive numbered source passages and an answer. Identify every factual claim in " +
		"the answer and check whether it is supported by the passages. Paraphrase is fine; the claim " +
		"just has to be entailed by passage content. List any claims that are NOT supported. " +
		"fullyGrounded is true only when there are no unsupported claims.";

	public async Task<GroundednessVerdict> JudgeAsync(
		IReadOnlyList<ScoredChunk> passages,
		string answerText,
		CancellationToken cancellationToken = default)
	{
		var prompt = new StringBuilder("Source passages:\n\n");
		for (var i = 0; i < passages.Count; i++)
		{
			prompt.AppendLine($"[{i + 1}] {passages[i].Chunk.Text}");
			prompt.AppendLine();
		}
		prompt.AppendLine("Answer to verify:");
		prompt.Append(answerText);

		var result = await judgeModel.CompleteStructuredAsync<GroundednessVerdict>(new ChatRequest
		{
			SystemPrompt = SystemPrompt,
			Messages = [ChatMessage.User(prompt.ToString())],
			MaxTokens = 1024,
		}, cancellationToken);

		return result.Value;
	}
}

/// <summary>Outcome of one golden question through the full answering pipeline.</summary>
public sealed record AnswerCaseResult(
	string QuestionId,
	bool Answerable,
	bool Answered,
	string AnswerText,
	bool? FullyGrounded,
	string[] UnsupportedClaims)
{
	/// <summary>Refusal behaviour was correct: answerable→answered, unanswerable→refused.</summary>
	public bool RefusalCorrect => Answerable == Answered;
}

public sealed record AnswerReport(
	IReadOnlyList<AnswerCaseResult> Cases,
	double RefusalCorrectnessRate,
	double FalseRefusalRate,
	double GroundednessRate)
{
	public static AnswerReport Aggregate(IReadOnlyList<AnswerCaseResult> cases)
	{
		var unanswerable = cases.Where(c => !c.Answerable).ToList();
		var answerable = cases.Where(c => c.Answerable).ToList();
		var judged = cases.Where(c => c.FullyGrounded is not null).ToList();

		return new AnswerReport(
			cases,
			RefusalCorrectnessRate: unanswerable.Count == 0
				? 1
				: (double)unanswerable.Count(c => !c.Answered) / unanswerable.Count,
			FalseRefusalRate: answerable.Count == 0
				? 0
				: (double)answerable.Count(c => !c.Answered) / answerable.Count,
			GroundednessRate: judged.Count == 0
				? 1
				: (double)judged.Count(c => c.FullyGrounded == true) / judged.Count);
	}
}

/// <summary>
/// Drives the FULL production answering pipeline (guardrails included) over
/// the golden set. Answered results get a groundedness verdict; refusals have
/// nothing to ground and are scored on refusal correctness alone.
/// </summary>
public sealed class AnswerEvaluator(IQuestionAnswerer answerer, GroundednessJudge judge)
{
	public async Task<AnswerReport> RunAsync(
		Guid matterId,
		IEnumerable<GoldenQuestion> questions,
		CancellationToken cancellationToken = default)
	{
		var cases = new List<AnswerCaseResult>();

		foreach (var question in questions)
		{
			var answer = await answerer.AnswerAsync(matterId, question.Question, cancellationToken);

			GroundednessVerdict? verdict = null;
			if (answer.Answered)
			{
				verdict = await judge.JudgeAsync(answer.Retrieved, answer.Text, cancellationToken);
			}

			cases.Add(new AnswerCaseResult(
				question.Id,
				question.Answerable,
				answer.Answered,
				answer.Text,
				verdict?.FullyGrounded,
				verdict?.UnsupportedClaims ?? []));
		}

		return AnswerReport.Aggregate(cases);
	}
}
