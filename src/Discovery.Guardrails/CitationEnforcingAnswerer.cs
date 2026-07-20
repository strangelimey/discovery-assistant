using Discovery.Core;

namespace Discovery.Guardrails;

/// <summary>
/// Guardrail: no citation, no answer. The answering pipeline asks the model
/// to cite and drops invalid citations - which means a confidently wrong
/// answer can arrive marked Answered with an EMPTY citation list. This
/// decorator is the enforcement: such an answer is withheld and replaced
/// with a refusal, in code, regardless of how sure the model sounded.
/// The retrieved chunks are preserved for audit and evaluation.
/// </summary>
public sealed class CitationEnforcingAnswerer(IQuestionAnswerer inner) : IQuestionAnswerer
{
	public async Task<MatterAnswer> AnswerAsync(
		Guid matterId, string question, CancellationToken cancellationToken = default)
	{
		var answer = await inner.AnswerAsync(matterId, question, cancellationToken);

		if (answer.Answered && answer.Citations.Count == 0)
		{
			return new MatterAnswer
			{
				Answered = false,
				Text = "An answer was generated but could not be supported by citations " +
					"to this matter's corpus, so it has been withheld.",
				Citations = [],
				Retrieved = answer.Retrieved,
			};
		}

		return answer;
	}
}
